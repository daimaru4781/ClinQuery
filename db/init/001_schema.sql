-- ClinQuery スキーマ
-- PostgreSQL コンテナの初回起動時（データボリュームが空のとき）に自動実行されます。
-- 氏名・住所・SSN などの直接識別子は、架空データであっても取り込まない方針です。

CREATE TABLE patients (
    id          uuid PRIMARY KEY,
    birth_date  date NOT NULL,
    death_date  date,
    gender      char(1) NOT NULL          -- 'M' / 'F'
);

CREATE TABLE encounters (
    id               uuid PRIMARY KEY,
    patient_id       uuid NOT NULL REFERENCES patients (id),
    start_at         timestamptz NOT NULL,
    stop_at          timestamptz,
    encounter_class  text,                -- ambulatory / inpatient / emergency など
    code             text,
    description      text
);

CREATE TABLE conditions (
    id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    patient_id    uuid NOT NULL REFERENCES patients (id),
    encounter_id  uuid REFERENCES encounters (id),
    start_date    date NOT NULL,
    stop_date     date,
    code          text NOT NULL,          -- SNOMED CT
    description   text
);

CREATE TABLE observations (
    id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    patient_id    uuid NOT NULL REFERENCES patients (id),
    encounter_id  uuid REFERENCES encounters (id),
    observed_at   timestamptz NOT NULL,
    category      text,
    code          text NOT NULL,          -- LOINC
    description   text,
    value_num     numeric,                -- 数値の検査値
    value_text    text,                   -- 数値でない結果
    units         text
);

CREATE TABLE medications (
    id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    patient_id    uuid NOT NULL REFERENCES patients (id),
    encounter_id  uuid REFERENCES encounters (id),
    start_at      timestamptz NOT NULL,
    stop_at       timestamptz,
    code          text NOT NULL,          -- RxNorm
    description   text
);

CREATE INDEX ix_encounters_patient    ON encounters   (patient_id, start_at);
CREATE INDEX ix_conditions_patient    ON conditions   (patient_id);
CREATE INDEX ix_conditions_code       ON conditions   (code);
CREATE INDEX ix_observations_patient  ON observations (patient_id, observed_at);
CREATE INDEX ix_observations_code     ON observations (code, observed_at);
CREATE INDEX ix_medications_patient   ON medications  (patient_id);
CREATE INDEX ix_medications_code      ON medications  (code);
