import { keepPreviousData, useQuery } from '@tanstack/react-query'
import type { SortingState } from '@tanstack/react-table'
import { useMemo, useState } from 'react'
import { searchPatients, type SortKey } from '../api'
import { CriteriaBuilder } from './CriteriaBuilder'
import { ExportPanel } from './ExportPanel'
import { Pagination } from './Pagination'
import { PatientTable } from './PatientTable'
import { StatsPanel } from './StatsPanel'
import { createRoot, createSample, findProblems, toCriterion, type Criterion, type GroupNode } from '../criteria'
import type { CriteriaTemplate } from '../templates'
import { TemplateSaveDialog } from './TemplateSaveDialog'

const PAGE_SIZE = 20

type Tab = 'list' | 'stats'

type Props = {
  /** 患者一覧と CSV 出力を使えるか（抽出担当・管理者）。閲覧者は集計グラフだけ */
  canViewPatients: boolean
}

export function ExtractPage({ canViewPatients }: Props) {
  // 編集中の条件と、実際に検索に使っている条件を分けて持つ
  const [draft, setDraft] = useState<GroupNode>(createRoot)
  const [applied, setApplied] = useState<Criterion | null>(null)
  const [page, setPage] = useState(1)
  const [sorting, setSorting] = useState<SortingState>([{ id: 'age', desc: true }])
  const [tab, setTab] = useState<Tab>(canViewPatients ? 'list' : 'stats')
  const [isExportOpen, setExportOpen] = useState(false)

  const problems = useMemo(() => findProblems(draft), [draft])
  const draftJson = useMemo(() => JSON.stringify(toCriterion(draft), null, 2), [draft])
  const isDirty = applied === null || JSON.stringify(applied, null, 2) !== draftJson

  const [saveOpen, setSaveOpen] = useState(false)
  const [loaded, setLoaded] = useState<CriteriaTemplate | null>(null)

  const sort = sorting[0]
  const request = {
    criteria: applied,
    page,
    pageSize: PAGE_SIZE,
    sortBy: sort?.id as SortKey | undefined,
    sortDir: sort ? (sort.desc ? 'desc' : 'asc') : undefined,
  } as const

  const { data, error, isPending, isFetching } = useQuery({
    queryKey: ['patients', request],
    queryFn: () => searchPatients(request),
    // ページ送り中も前の結果を表示したままにする
    placeholderData: keepPreviousData,
    // 閲覧者は患者一覧を見られないので、取りに行かない
    enabled: canViewPatients,
  })

  const handleSearch = () => {
    if (problems.size > 0) return
    setApplied(toCriterion(draft))
    setPage(1)
  }

  const handleReset = () => {
    setDraft(createRoot())
    setApplied(null)
    setPage(1)
  }

  const handleSortingChange = (next: SortingState) => {
    setSorting(next)
    setPage(1)
  }

  return (
    <>
      <section className="panel">
        <div className="panel-header">
          <h2>抽出条件</h2>
          <div className="header-buttons">
            <button type="button" className="secondary small" onClick={() => setDraft(createSample())}>
              サンプル条件を読み込む
            </button>
            <button type="button" className="secondary small" onClick={() => setSaveOpen(true)} disabled={problems.size > 0 || draft.children.length === 0}>
              条件を保存
            </button>
          </div>
          {saveOpen && (
            <TemplateSaveDialog
              open
              criteria={toCriterion(draft)}
              loaded={loaded}
              onClose={() => setSaveOpen(false)}
              onSaved={setLoaded}
            />
          )}
        </div>

        <CriteriaBuilder root={draft} problems={problems} onChange={setDraft} />

        <div className="actions">
          <button type="button" onClick={handleSearch} disabled={problems.size > 0}>
            この条件で抽出
          </button>
          <button type="button" className="secondary" onClick={handleReset}>
            条件をクリア
          </button>
          {problems.size > 0 && <span className="error">入力に問題が {problems.size} 件あります</span>}
          {problems.size === 0 && isDirty && applied !== null && (
            <span className="muted">条件が変更されています。「この条件で抽出」で結果に反映されます</span>
          )}
        </div>

        <details className="json-preview">
          <summary>API に送る条件（JSON）</summary>
          <pre>{draftJson}</pre>
        </details>
      </section>

      <section className="panel">
        <div className="results-header">
          <h2>抽出結果</h2>
          {data && (
            <span className="count">
              該当 <strong>{data.total.toLocaleString()}</strong> 人
            </span>
          )}
          {isFetching && !isPending && <span className="loading">更新中…</span>}
          {canViewPatients && (
            <button
              type="button"
              className="secondary small push-right"
              onClick={() => setExportOpen((open) => !open)}
              aria-expanded={isExportOpen}
            >
              CSV で出力
            </button>
          )}
        </div>

        {canViewPatients && isExportOpen && (
          <ExportPanel
            criteria={applied}
            total={data?.total}
            sortBy={request.sortBy}
            sortDir={request.sortDir}
            onClose={() => setExportOpen(false)}
          />
        )}

        <div className="tabs" role="tablist">
          {canViewPatients && (
            <button type="button" role="tab" aria-selected={tab === 'list'} onClick={() => setTab('list')}>
              患者一覧
            </button>
          )}
          <button type="button" role="tab" aria-selected={tab === 'stats'} onClick={() => setTab('stats')}>
            集計グラフ
          </button>
        </div>

        {canViewPatients && tab === 'list' && (
          <>
            {error && <p className="error">{error.message}</p>}
            {isPending && <p className="muted">読み込み中…</p>}
            {data && (
              <>
                <PatientTable rows={data.items} sorting={sorting} onSortingChange={handleSortingChange} />
                <Pagination page={page} pageSize={PAGE_SIZE} total={data.total} onChange={setPage} />
              </>
            )}
          </>
        )}

        {/* 集計は、タブを開いたときだけ取りに行く */}
        {tab === 'stats' && <StatsPanel criteria={applied} />}
      </section>
    </>
  )
}
