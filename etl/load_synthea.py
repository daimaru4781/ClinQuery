"""Synthea の CSV 出力を PostgreSQL に取り込むスクリプト。

使い方:
    python load_synthea.py --csv-dir ./data/synthea/csv

接続先は環境変数 DATABASE_URL（例: postgresql://clinquery:clinquery@localhost:5432/clinquery）。
実行のたびに全テーブルを空にしてから入れ直すので、何度でもやり直せます。

Synthea はバージョンによって CSV の列が増減するため、列は位置ではなく
ヘッダー名で選びます。使わない列（氏名・住所・SSN など）は読み飛ばします。
"""

from __future__ import annotations

import argparse
import csv
import os
import sys
import time
from dataclasses import dataclass
from decimal import Decimal, InvalidOperation
from pathlib import Path
from typing import Callable, Iterator

import psycopg

# 1 行を変換する関数。None を返した行は取り込まない。
RowMapper = Callable[[dict[str, str]], tuple | None]


def empty_to_none(value: str | None) -> str | None:
    if value is None:
        return None
    value = value.strip()
    return value or None


def to_decimal(value: str | None) -> Decimal | None:
    value = empty_to_none(value)
    if value is None:
        return None
    try:
        return Decimal(value)
    except InvalidOperation:
        return None


def map_patient(r: dict[str, str]) -> tuple:
    return (
        r["Id"],
        r["BIRTHDATE"],
        empty_to_none(r.get("DEATHDATE")),
        r["GENDER"],
    )


def map_encounter(r: dict[str, str]) -> tuple:
    return (
        r["Id"],
        r["PATIENT"],
        r["START"],
        empty_to_none(r.get("STOP")),
        empty_to_none(r.get("ENCOUNTERCLASS")),
        empty_to_none(r.get("CODE")),
        empty_to_none(r.get("DESCRIPTION")),
    )


def map_condition(r: dict[str, str]) -> tuple:
    return (
        r["PATIENT"],
        empty_to_none(r.get("ENCOUNTER")),
        r["START"],
        empty_to_none(r.get("STOP")),
        r["CODE"],
        empty_to_none(r.get("DESCRIPTION")),
    )


def map_observation(r: dict[str, str]) -> tuple:
    raw_value = empty_to_none(r.get("VALUE"))
    is_numeric = (r.get("TYPE") or "").lower() == "numeric"
    value_num = to_decimal(raw_value) if is_numeric else None
    value_text = None if value_num is not None else raw_value
    return (
        r["PATIENT"],
        empty_to_none(r.get("ENCOUNTER")),
        r["DATE"],
        empty_to_none(r.get("CATEGORY")),
        r["CODE"],
        empty_to_none(r.get("DESCRIPTION")),
        value_num,
        value_text,
        empty_to_none(r.get("UNITS")),
    )


def map_medication(r: dict[str, str]) -> tuple:
    return (
        r["PATIENT"],
        empty_to_none(r.get("ENCOUNTER")),
        r["START"],
        empty_to_none(r.get("STOP")),
        r["CODE"],
        empty_to_none(r.get("DESCRIPTION")),
    )


@dataclass(frozen=True)
class TableSpec:
    csv_name: str
    table: str
    columns: tuple[str, ...]
    mapper: RowMapper


# 外部キーの都合で、この順番に取り込む
TABLES: tuple[TableSpec, ...] = (
    TableSpec("patients.csv", "patients",
              ("id", "birth_date", "death_date", "gender"), map_patient),
    TableSpec("encounters.csv", "encounters",
              ("id", "patient_id", "start_at", "stop_at", "encounter_class", "code", "description"),
              map_encounter),
    TableSpec("conditions.csv", "conditions",
              ("patient_id", "encounter_id", "start_date", "stop_date", "code", "description"),
              map_condition),
    TableSpec("observations.csv", "observations",
              ("patient_id", "encounter_id", "observed_at", "category", "code", "description",
               "value_num", "value_text", "units"),
              map_observation),
    TableSpec("medications.csv", "medications",
              ("patient_id", "encounter_id", "start_at", "stop_at", "code", "description"),
              map_medication),
)


def read_rows(path: Path, mapper: RowMapper) -> Iterator[tuple]:
    with path.open(newline="", encoding="utf-8") as f:
        for row in csv.DictReader(f):
            mapped = mapper(row)
            if mapped is not None:
                yield mapped


def load_table(conn: psycopg.Connection, spec: TableSpec, csv_dir: Path) -> int:
    path = csv_dir / spec.csv_name
    if not path.exists():
        raise FileNotFoundError(f"{path} が見つかりません。Synthea の CSV 出力先を確認してください。")

    column_list = ", ".join(spec.columns)
    count = 0
    with conn.cursor() as cur:
        with cur.copy(f"COPY {spec.table} ({column_list}) FROM STDIN") as copy:
            for row in read_rows(path, spec.mapper):
                copy.write_row(row)
                count += 1
    return count


def main() -> int:
    parser = argparse.ArgumentParser(description="Synthea の CSV を PostgreSQL に取り込みます")
    parser.add_argument("--csv-dir", type=Path, required=True, help="Synthea の csv フォルダ")
    args = parser.parse_args()

    database_url = os.environ.get("DATABASE_URL")
    if not database_url:
        print("環境変数 DATABASE_URL を設定してください。", file=sys.stderr)
        return 1

    started = time.perf_counter()
    with psycopg.connect(database_url) as conn:
        # 1 トランザクションで入れ替えるので、途中で失敗しても元のデータが残る
        table_names = ", ".join(spec.table for spec in TABLES)
        conn.execute(f"TRUNCATE {table_names} RESTART IDENTITY")
        for spec in TABLES:
            t0 = time.perf_counter()
            count = load_table(conn, spec, args.csv_dir)
            print(f"{spec.table:<13} {count:>10,} 行  ({time.perf_counter() - t0:.1f} 秒)")
        conn.execute("ANALYZE")

    print(f"完了しました（合計 {time.perf_counter() - started:.1f} 秒）")
    return 0


if __name__ == "__main__":
    sys.exit(main())
