import {
  createColumnHelper,
  flexRender,
  getCoreRowModel,
  useReactTable,
  type SortingState,
  type Updater,
} from '@tanstack/react-table'
import type { PatientListItem } from '../api'

type Props = {
  rows: PatientListItem[]
  sorting: SortingState
  onSortingChange: (sorting: SortingState) => void
}

const genderLabel = { M: '男性', F: '女性' } as const

// 日付だけの値（2024-03-15）はタイムゾーンでずれないよう文字列のまま整形し、
// 日時の値（2024-03-15T10:00:00Z）は表示する環境の現地時刻に直す
const formatDate = (value: string | null) => {
  if (!value) return '—'
  if (/^\d{4}-\d{2}-\d{2}$/.test(value)) return value.replaceAll('-', '/')
  return new Date(value).toLocaleDateString('ja-JP')
}

const column = createColumnHelper<PatientListItem>()

// 列の id は API の sortBy と同じ名前にしておく（並べ替えはサーバー側で行う）
const columns = [
  column.accessor('id', {
    header: '患者ID',
    cell: (info) => <code title={info.getValue()}>{info.getValue().slice(0, 8)}</code>,
    enableSorting: false,
  }),
  column.accessor('gender', {
    header: '性別',
    cell: (info) => genderLabel[info.getValue()],
    enableSorting: false,
  }),
  column.accessor('birthDate', {
    header: '生年月日',
    cell: (info) => formatDate(info.getValue()),
  }),
  column.accessor('age', {
    header: '年齢',
    cell: (info) => `${info.getValue()}歳`,
  }),
  column.accessor('conditionCount', {
    header: '病名数',
  }),
  column.accessor('lastEncounterAt', {
    header: '最終受診日',
    cell: (info) => formatDate(info.getValue()),
  }),
  column.accessor('deathDate', {
    header: '状態',
    cell: (info) => (info.getValue() ? <span className="badge">死亡 {formatDate(info.getValue())}</span> : ''),
    enableSorting: false,
  }),
]

export function PatientTable({ rows, sorting, onSortingChange }: Props) {
  const table = useReactTable({
    data: rows,
    columns,
    state: { sorting },
    onSortingChange: (updater: Updater<SortingState>) =>
      onSortingChange(typeof updater === 'function' ? updater(sorting) : updater),
    manualSorting: true,
    enableMultiSort: false,
    getCoreRowModel: getCoreRowModel(),
  })

  if (rows.length === 0) {
    return <p className="muted">条件に合う患者はいません。</p>
  }

  return (
    <div className="table-wrap">
      <table>
        <thead>
          {table.getHeaderGroups().map((headerGroup) => (
            <tr key={headerGroup.id}>
              {headerGroup.headers.map((header) => {
                const canSort = header.column.getCanSort()
                const sorted = header.column.getIsSorted()
                return (
                  <th
                    key={header.id}
                    className={canSort ? 'sortable' : undefined}
                    onClick={canSort ? header.column.getToggleSortingHandler() : undefined}
                    aria-sort={sorted === 'asc' ? 'ascending' : sorted === 'desc' ? 'descending' : undefined}
                  >
                    {flexRender(header.column.columnDef.header, header.getContext())}
                    {sorted === 'asc' && ' ▲'}
                    {sorted === 'desc' && ' ▼'}
                  </th>
                )
              })}
            </tr>
          ))}
        </thead>
        <tbody>
          {table.getRowModel().rows.map((row) => (
            <tr key={row.id}>
              {row.getVisibleCells().map((cell) => (
                <td key={cell.id}>{flexRender(cell.column.columnDef.cell, cell.getContext())}</td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
