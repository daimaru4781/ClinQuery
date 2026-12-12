import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import {
  downloadCsv,
  exportColumnLabels,
  type AgeGrouping,
  type DatePrecision,
  type ExportAnonymization,
  type ExportColumn,
  type IdMode,
  type SortKey,
} from '../api'
import type { Criterion } from '../criteria'

/** CSV に出せる列（並びは API と同じ） */
const columns = (Object.keys(exportColumnLabels) as ExportColumn[]).map((key) => ({ key, label: exportColumnLabels[key] }))

const idModes: { value: IdMode; label: string; hint: string }[] = [
  { value: 'keep', label: 'そのまま', hint: '院内での確認用。院外に渡すときは置き換えてください' },
  { value: 'sequential', label: '連番に置き換える', hint: '1回きりの提供向き。行を並べ替えてから P000001 から振ります' },
  {
    value: 'pseudonym',
    label: '仮IDに置き換える',
    hint: '同じ提供先に続けて渡す向き。同じ人は同じ仮IDになり、提供先が違えば別の仮IDになります',
  },
]

const datePrecisions: { value: DatePrecision; label: string }[] = [
  { value: 'day', label: '日まで（そのまま）' },
  { value: 'month', label: '年月まで' },
  { value: 'year', label: '年まで' },
]

const ageGroupings: { value: AgeGrouping; label: string }[] = [
  { value: 'exact', label: 'そのまま' },
  { value: 'fiveYears', label: '5歳刻み（90歳以上はまとめる）' },
  { value: 'tenYears', label: '10歳刻み（90歳以上はまとめる）' },
]

/**
 * 院外に渡すときのおすすめ。生年月日は年月まででもほぼ1人ずつ違い、少人数の除外でほとんどの行が消えるので出さない
 * （年齢の区分で代わりにする）
 */
const recommended = { idMode: 'sequential', datePrecision: 'month', ageGrouping: 'fiveYears', k: 5 } as const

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
  const [idMode, setIdMode] = useState<IdMode>('keep')
  const [recipient, setRecipient] = useState('')
  const [datePrecision, setDatePrecision] = useState<DatePrecision>('day')
  const [ageGrouping, setAgeGrouping] = useState<AgeGrouping>('exact')
  const [useMinGroup, setUseMinGroup] = useState(false)
  const [minGroupSize, setMinGroupSize] = useState('5')

  const k = Number(minGroupSize)
  const problems = [
    selected.size === 0 && '項目を1つ以上選んでください',
    idMode === 'pseudonym' && recipient.trim() === '' && '仮IDにするときは提供先を入力してください',
    useMinGroup && !(Number.isInteger(k) && k >= 2 && k <= 100) && '少人数の除外は 2〜100 人で指定してください',
  ].filter((p): p is string => typeof p === 'string')

  const anonymization: ExportAnonymization = {
    idMode,
    ...(idMode === 'pseudonym' && { recipient: recipient.trim() }),
    datePrecision,
    ageGrouping,
    ...(useMinGroup && { minGroupSize: k }),
  }
  const isIdentifiable = idMode === 'keep' && selected.has('id')

  // 結果（成功・エラー）は、その結果を出した設定のままのときだけ表示する（設定を変えたら前の結果は消す）
  const settingsKey = JSON.stringify({ columns: [...selected].sort(), anonymization })

  const download = useMutation({
    mutationFn: (_settingsKey: string) =>
      downloadCsv(
        // 列は選んだ順ではなく、いつも決まった順で出す
        {
          criteria,
          columns: columns.filter((c) => selected.has(c.key)).map((c) => c.key),
          sortBy,
          sortDir,
          anonymization,
        },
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

  const applyRecommended = () => {
    setSelected((current) => {
      const next = new Set(current)
      next.delete('birthDate')
      return next
    })
    setIdMode(recommended.idMode)
    setDatePrecision(recommended.datePrecision)
    setAgeGrouping(recommended.ageGrouping)
    setUseMinGroup(true)
    setMinGroupSize(String(recommended.k))
  }

  return (
    <div className="export-panel">
      <div className="export-header">
        <strong>CSV で出力</strong>
        <span className="muted">
          今の抽出結果{total !== undefined && `（${total.toLocaleString()}人）`}を出力します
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

      <fieldset className="anonymize">
        <legend>
          匿名化
          <button type="button" className="secondary small" onClick={applyRecommended}>
            院外に渡すときのおすすめにする
          </button>
          <span className="hint">連番・日付は年月まで・年齢5歳刻み・5人未満を除外・生年月日は出さない</span>
        </legend>

        <div className="anonymize-row">
          <span className="anonymize-label">患者ID</span>
          <div className="anonymize-options">
            {idModes.map((m) => (
              <label key={m.value} className="radio" title={m.hint}>
                <input type="radio" name="idMode" checked={idMode === m.value} onChange={() => setIdMode(m.value)} />
                {m.label}
              </label>
            ))}
            <p className="hint">{idModes.find((m) => m.value === idMode)?.hint}</p>
            {idMode === 'pseudonym' && (
              <label className="recipient">
                提供先
                <input
                  value={recipient}
                  onChange={(e) => setRecipient(e.target.value)}
                  placeholder="例：〇〇大学 △△研究室"
                  maxLength={100}
                />
              </label>
            )}
          </div>
        </div>

        <div className="anonymize-row">
          <span className="anonymize-label">日付</span>
          <div className="anonymize-options">
            <select value={datePrecision} onChange={(e) => setDatePrecision(e.target.value as DatePrecision)}>
              {datePrecisions.map((d) => (
                <option key={d.value} value={d.value}>
                  {d.label}
                </option>
              ))}
            </select>
            <span className="hint">生年月日・死亡日・最終受診日</span>
          </div>
        </div>

        <div className="anonymize-row">
          <span className="anonymize-label">年齢</span>
          <div className="anonymize-options">
            <select value={ageGrouping} onChange={(e) => setAgeGrouping(e.target.value as AgeGrouping)}>
              {ageGroupings.map((a) => (
                <option key={a.value} value={a.value}>
                  {a.label}
                </option>
              ))}
            </select>
          </div>
        </div>

        <div className="anonymize-row">
          <span className="anonymize-label">少人数の除外</span>
          <div className="anonymize-options">
            <label className="radio">
              <input type="checkbox" checked={useMinGroup} onChange={(e) => setUseMinGroup(e.target.checked)} />
              同じ属性の人が
              <input
                type="number"
                min={2}
                max={100}
                value={minGroupSize}
                onChange={(e) => setMinGroupSize(e.target.value)}
                disabled={!useMinGroup}
                className="tiny"
                aria-label="除外する人数のしきい値"
              />
              人未満の行は出力しない
            </label>
            <p className="hint">
              性別・生年月日・年齢・死亡日のうち、出力する項目の組み合わせで数えます（珍しい組み合わせから個人が特定されるのを防ぐ）
            </p>
          </div>
        </div>
      </fieldset>

      {isIdentifiable && (
        <p className="notice">患者IDがそのまま出力されます。院外に渡すときは、連番か仮IDに置き換えてください。</p>
      )}

      <div className="actions">
        <button
          type="button"
          onClick={() => download.mutate(settingsKey)}
          disabled={problems.length > 0 || download.isPending || total === 0}
        >
          {download.isPending ? '作成中…' : 'CSV をダウンロード'}
        </button>
        {problems.map((p) => (
          <span key={p} className="error">
            {p}
          </span>
        ))}
        {total === 0 && <span className="muted">該当する患者がいません</span>}
        {download.error && download.variables === settingsKey && <span className="error">{download.error.message}</span>}
        {download.data && download.variables === settingsKey && (
          <span className="muted">
            ダウンロードしました
            {download.data.removed > 0 && `（同じ属性の人が少ないため ${download.data.removed.toLocaleString()}人を除きました）`}
            。UTF-8・BOM 付きなので Excel でそのまま開けます
          </span>
        )}
      </div>
    </div>
  )
}
