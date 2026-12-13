type Props = {
  page: number
  pageSize: number
  total: number
  onChange: (page: number) => void
}

export function Pagination({ page, pageSize, total, onChange }: Props) {
  const lastPage = Math.max(1, Math.ceil(total / pageSize))
  const from = total === 0 ? 0 : (page - 1) * pageSize + 1
  const to = Math.min(page * pageSize, total)

  return (
    <nav className="pagination" aria-label="ページ送り">
      <button type="button" className="secondary" onClick={() => onChange(1)} disabled={page <= 1}>
        最初
      </button>
      <button type="button" className="secondary" onClick={() => onChange(page - 1)} disabled={page <= 1}>
        前へ
      </button>
      <span>
        {from.toLocaleString()}–{to.toLocaleString()} 件目 / 全 {total.toLocaleString()} 件（{page} / {lastPage} ページ）
      </span>
      <button type="button" className="secondary" onClick={() => onChange(page + 1)} disabled={page >= lastPage}>
        次へ
      </button>
      <button type="button" className="secondary" onClick={() => onChange(lastPage)} disabled={page >= lastPage}>
        最後
      </button>
    </nav>
  )
}
