import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useMemo, useState, type FormEvent } from 'react'
import { fetchAuditLogs, type AuditLogEntry, type AuditLogFilter } from '../api'
import { actionLabels, describeDetail, sensitiveActions, type CodeNames } from '../audit'
import { useLookup } from '../lookups'
import { Pagination } from './Pagination'

const PAGE_SIZE = 50

/** ブラウザの地域の日付（yyyy-mm-dd） */
function localDate(date: Date) {
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}

function lastWeek() {
  const to = new Date()
  const from = new Date(to)
  from.setDate(to.getDate() - 6)
  return { from: localDate(from), to: localDate(to) }
}

type Draft = { from: string; to: string; userName: string; action: string; failedOnly: boolean }

export function AuditLogPage() {
  const [draft, setDraft] = useState<Draft>(() => ({ ...lastWeek(), userName: '', action: '', failedOnly: false }))
  const [applied, setApplied] = useState<Draft>(draft)
  const [page, setPage] = useState(1)

  const filter: AuditLogFilter = { ...applied, page, pageSize: PAGE_SIZE }
  const logs = useQuery({
    queryKey: ['auditLogs', filter],
    queryFn: () => fetchAuditLogs(filter),
    placeholderData: keepPreviousData,
  })

  const names = useCodeNames()

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault()
    setApplied(draft)
    setPage(1)
  }

  const update = <K extends keyof Draft>(key: K, value: Draft[K]) => setDraft((d) => ({ ...d, [key]: value }))

  return (
    <section className="panel">
      <h2>監査ログ</h2>
      <p className="muted small-note top">
        誰が・いつ・どんな条件で・何人分のデータに触れたかの記録です。記録は追記のみで、変更・削除はできません。
      </p>

      <form className="audit-filter" onSubmit={handleSubmit}>
        <label>
          期間
          <span className="inline">
            <input type="date" value={draft.from} onChange={(e) => update('from', e.target.value)} aria-label="期間の開始" />
            <span>〜</span>
            <input type="date" value={draft.to} onChange={(e) => update('to', e.target.value)} aria-label="期間の終了" />
          </span>
        </label>
        <label>
          利用者（ユーザー名）
          <input value={draft.userName} onChange={(e) => update('userName', e.target.value)} placeholder="すべて" />
        </label>
        <label>
          操作
          <select value={draft.action} onChange={(e) => update('action', e.target.value)}>
            <option value="">すべて</option>
            {Object.entries(actionLabels).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </label>
        <label className="inline-check">
          <input type="checkbox" checked={draft.failedOnly} onChange={(e) => update('failedOnly', e.target.checked)} />
          失敗だけ
        </label>
        <button type="submit">絞り込む</button>
      </form>

      {logs.error && <p className="error">{logs.error.message}</p>}
      {logs.isPending && <p className="muted">読み込み中…</p>}
      {logs.data && logs.data.items.length === 0 && <p className="muted">該当する記録はありません。</p>}
      {logs.data && logs.data.items.length > 0 && (
        <>
          <div className="table-wrap">
            <table className="audit-table">
              <thead>
                <tr>
                  <th>日時</th>
                  <th>利用者</th>
                  <th>操作</th>
                  <th className="num">対象人数</th>
                  <th>内容</th>
                </tr>
              </thead>
              <tbody>
                {logs.data.items.map((entry) => (
                  <AuditRow key={entry.id} entry={entry} names={names} />
                ))}
              </tbody>
            </table>
          </div>
          <Pagination page={page} pageSize={PAGE_SIZE} total={logs.data.total} onChange={setPage} />
        </>
      )}
    </section>
  )
}

function AuditRow({ entry, names }: { entry: AuditLogEntry; names: CodeNames }) {
  const [isOpen, setOpen] = useState(false)
  const summary = describeDetail(entry.action, entry.detail, names)

  return (
    <tr className={entry.succeeded ? undefined : 'failed'}>
      <td className="nowrap">
        {new Date(entry.occurredAt).toLocaleString('ja-JP', { dateStyle: 'short', timeStyle: 'medium' })}
      </td>
      <td className="nowrap">
        <code>{entry.userName}</code>
      </td>
      <td className="nowrap">
        <span className={sensitiveActions.has(entry.action) ? 'tag sensitive' : 'tag'}>
          {actionLabels[entry.action] ?? entry.action}
        </span>
        {!entry.succeeded && <span className="tag warn">失敗</span>}
      </td>
      <td className="num">{entry.resultCount === null ? '' : `${entry.resultCount.toLocaleString()}人`}</td>
      <td className="detail-cell">
        <span>{summary}</span>
        {entry.detail && (
          <button type="button" className="link-button" onClick={() => setOpen((open) => !open)} aria-expanded={isOpen}>
            {isOpen ? '閉じる' : '記録をそのまま見る'}
          </button>
        )}
        {isOpen && (
          <pre className="raw-detail">
            {JSON.stringify({ ...entry.detail, ipAddress: entry.ipAddress ?? undefined }, null, 2)}
          </pre>
        )}
      </td>
    </tr>
  )
}

/** 病名・検査・処方のコードを表示名に変える（一覧は条件ビルダーと同じものを使う） */
function useCodeNames(): CodeNames {
  const conditions = useLookup('conditions')
  const observations = useLookup('observationCodes')
  const medications = useLookup('medications')

  return useMemo(() => {
    const maps = {
      condition: new Map(conditions.data?.map((c) => [c.code, c.description])),
      observation: new Map(observations.data?.map((c) => [c.code, c.description])),
      medication: new Map(medications.data?.map((c) => [c.code, c.description])),
    }
    return (kind, code) => maps[kind].get(code)
  }, [conditions.data, observations.data, medications.data])
}
