import { useQuery } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { fetchConditions, type Gender, type PatientFilters } from '../api'

type Props = {
  initial: PatientFilters
  onSearch: (filters: PatientFilters) => void
}

// 入力中の値は文字列で持ち、「検索」を押したときに API 用の型に変換する
type Draft = {
  gender: '' | Gender
  minAge: string
  maxAge: string
  conditionCode: string
}

const emptyDraft: Draft = { gender: '', minAge: '', maxAge: '', conditionCode: '' }

function toDraft(filters: PatientFilters): Draft {
  return {
    gender: filters.gender ?? '',
    minAge: filters.minAge?.toString() ?? '',
    maxAge: filters.maxAge?.toString() ?? '',
    conditionCode: filters.conditionCode ?? '',
  }
}

function toFilters(draft: Draft): PatientFilters {
  return {
    gender: draft.gender || undefined,
    minAge: draft.minAge === '' ? undefined : Number(draft.minAge),
    maxAge: draft.maxAge === '' ? undefined : Number(draft.maxAge),
    conditionCode: draft.conditionCode || undefined,
  }
}

export function SearchForm({ initial, onSearch }: Props) {
  const [draft, setDraft] = useState<Draft>(() => toDraft(initial))
  const conditions = useQuery({ queryKey: ['conditions'], queryFn: () => fetchConditions() })

  const update = <K extends keyof Draft>(key: K, value: Draft[K]) =>
    setDraft((current) => ({ ...current, [key]: value }))

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault()
    onSearch(toFilters(draft))
  }

  const handleReset = () => {
    setDraft(emptyDraft)
    onSearch({})
  }

  return (
    <form className="search-form" onSubmit={handleSubmit}>
      <h2>抽出条件</h2>

      <div className="fields">
        <label>
          性別
          <select value={draft.gender} onChange={(e) => update('gender', e.target.value as Draft['gender'])}>
            <option value="">指定なし</option>
            <option value="M">男性</option>
            <option value="F">女性</option>
          </select>
        </label>

        <label>
          年齢
          <span className="range">
            <input
              type="number"
              min={0}
              max={150}
              value={draft.minAge}
              onChange={(e) => update('minAge', e.target.value)}
              aria-label="年齢の下限"
            />
            <span>〜</span>
            <input
              type="number"
              min={0}
              max={150}
              value={draft.maxAge}
              onChange={(e) => update('maxAge', e.target.value)}
              aria-label="年齢の上限"
            />
            <span>歳</span>
          </span>
        </label>

        <label className="wide">
          病名
          <select value={draft.conditionCode} onChange={(e) => update('conditionCode', e.target.value)}>
            <option value="">指定なし</option>
            {conditions.data?.map((c) => (
              <option key={c.code} value={c.code}>
                {c.description}（{c.patientCount.toLocaleString()}人）
              </option>
            ))}
          </select>
          {conditions.error && <span className="error">病名の一覧を取得できませんでした</span>}
        </label>
      </div>

      <div className="actions">
        <button type="submit">検索</button>
        <button type="button" className="secondary" onClick={handleReset}>
          条件をクリア
        </button>
      </div>
    </form>
  )
}
