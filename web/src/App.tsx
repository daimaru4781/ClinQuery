import { keepPreviousData, useQuery } from '@tanstack/react-query'
import type { SortingState } from '@tanstack/react-table'
import { useState } from 'react'
import { searchPatients, type PatientFilters, type SortKey } from './api'
import { Pagination } from './components/Pagination'
import { PatientTable } from './components/PatientTable'
import { SearchForm } from './components/SearchForm'

const PAGE_SIZE = 20

export default function App() {
  const [filters, setFilters] = useState<PatientFilters>({})
  const [page, setPage] = useState(1)
  const [sorting, setSorting] = useState<SortingState>([{ id: 'age', desc: true }])

  const sort = sorting[0]
  const params = {
    ...filters,
    page,
    pageSize: PAGE_SIZE,
    sortBy: sort?.id as SortKey | undefined,
    sortDir: sort ? (sort.desc ? 'desc' : 'asc') : undefined,
  } as const

  const { data, error, isPending, isFetching } = useQuery({
    queryKey: ['patients', params],
    queryFn: () => searchPatients(params),
    // ページ送り中も前の結果を表示したままにする
    placeholderData: keepPreviousData,
  })

  const handleSearch = (next: PatientFilters) => {
    setFilters(next)
    setPage(1)
  }

  const handleSortingChange = (next: SortingState) => {
    setSorting(next)
    setPage(1)
  }

  return (
    <div className="app">
      <header className="app-header">
        <h1>ClinQuery</h1>
        <p>臨床データ抽出・集計ツール（架空データ：Synthea）</p>
      </header>

      <main>
        <SearchForm initial={filters} onSearch={handleSearch} />

        <section className="results">
          <div className="results-header">
            <h2>検索結果</h2>
            {data && (
              <span className="count">
                該当 <strong>{data.total.toLocaleString()}</strong> 人
              </span>
            )}
            {isFetching && !isPending && <span className="loading">更新中…</span>}
          </div>

          {error && <p className="error">{error.message}</p>}
          {isPending && <p className="muted">読み込み中…</p>}

          {data && (
            <>
              <PatientTable rows={data.items} sorting={sorting} onSortingChange={handleSortingChange} />
              <Pagination page={page} pageSize={PAGE_SIZE} total={data.total} onChange={setPage} />
            </>
          )}
        </section>
      </main>
    </div>
  )
}
