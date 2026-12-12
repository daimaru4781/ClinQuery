import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { downloadCsv, type ExportColumn, type SortKey } from '../api'
import type { Criterion } from '../criteria'

/** CSV に出せる列。並びは API の PatientCsv.Columns と同じ */
const columns: { key: ExportColumn; label: string }[] = [
  { key: 'id', label: '患者ID' },
  { key: 'gender', label: '性別' },
  { key: 'birthDate', label: '生年月日' },
  { key: 'age', label: '年齢' },
  { key: 'conditionCount', label: '病名数' },
  { key: 'lastEncounterAt', label: '最終受診日' },
  { key: 'deathDate', label: '死亡日' },
]

type Props = {
  criteria: Criterion | null
  total: number | undefined
  sortBy?: SortKey
  sortDir?: 'asc' | 'desc'
  onClose: () => void
}

const pad = (n: number) => String(n).padStart(2, '0')

function fileName(now = new Date()) {
  const date = `${now.getFullYear()}${pad(now.getMonth() + 1)}${pad(now.getDate())}`
  const time = `${pad(now.getHours())}${pad(now.getMinutes())}${pad(now.getSeconds())}`
  return `clinquery-patients-${date}-${time}.csv`
}

export function ExportPanel({ criteria, total, sortBy, sortDir, onClose }: Props) {
  const [selected, setSelected] = useState<Set<ExportColumn>>(() => new Set(columns.map((c) => c.key)))

  const download = useMutation({
    mutationFn: () =>
      downloadCsv(
        // 列は選んだ順ではなく、いつも決まった順で出す
        { criteria, columns: columns.filter((c) => selected.has(c.key)).map((c) => c.key), sortBy, sortDir },
        fileName(),
      ),
  })

  const toggle = (key: ExportColumn) =>
    setSelected((current) => {
      const next = new Set(current)
      if (next.has(key)) next.delete(key)
      else next.add(key)
      return next
    })

  return (
    <div className="export-panel">
      <div className="export-header">
        <strong>CSV で出力</strong>
        <span className="muted">
          今の抽出結果{total !== undefined && `（${total.toLocaleString()}人）`}を、一覧と同じ並び順で出力します
        </span>
        <button type="button" className="icon" onClick={onClose} aria-label="閉じる">
          ×
        </button>
      </div>

      <fieldset className="export-columns">
        <legend>出力する項目</legend>
        {columns.map((c) => (
          <label key={c.key}>
            <input type="checkbox" checked={selected.has(c.key)} onChange={() => toggle(c.key)} />
            {c.label}
          </label>
        ))}
      </fieldset>

      <div className="actions">
        <button
          type="button"
          onClick={() => download.mutate()}
          disabled={selected.size === 0 || download.isPending || total === 0}
        >
          {download.isPending ? '作成中…' : 'CSV をダウンロード'}
        </button>
        {selected.size === 0 && <span className="error">項目を1つ以上選んでください</span>}
        {total === 0 && <span className="muted">該当する患者がいません</span>}
        {download.error && <span className="error">{download.error.message}</span>}
        {download.isSuccess && <span className="muted">ダウンロードしました（UTF-8・BOM 付き。Excel でそのまま開けます）</span>}
      </div>
    </div>
  )
}
