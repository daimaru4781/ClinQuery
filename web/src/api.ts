// API の型と呼び出し。C# 側の Models/PatientModels.cs と対応している。

export type Gender = 'M' | 'F'

export type PatientFilters = {
  gender?: Gender
  minAge?: number
  maxAge?: number
  conditionCode?: string
}

export type SortKey = 'age' | 'birthDate' | 'conditionCount' | 'lastEncounterAt'

export type PatientSearchParams = PatientFilters & {
  page: number
  pageSize: number
  sortBy?: SortKey
  sortDir?: 'asc' | 'desc'
}

export type PatientListItem = {
  id: string
  gender: Gender
  birthDate: string
  deathDate: string | null
  age: number
  conditionCount: number
  lastEncounterAt: string | null
}

export type PagedResult<T> = {
  items: T[]
  total: number
  page: number
  pageSize: number
}

export type ConditionSummary = {
  code: string
  description: string
  patientCount: number
}

export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

async function getJson<T>(path: string, params: Record<string, string | number | undefined> = {}): Promise<T> {
  const search = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== '') search.set(key, String(value))
  }
  const query = search.toString()
  const response = await fetch(query ? `${path}?${query}` : path)

  if (!response.ok) {
    // ASP.NET Core の ProblemDetails から、読めるメッセージを取り出す
    let message = `API エラー（${response.status}）`
    try {
      const problem = await response.json()
      if (problem.errors) {
        message = Object.values(problem.errors as Record<string, string[]>).flat().join(' ')
      } else if (problem.title) {
        message = problem.title
      }
    } catch {
      // JSON でなければ既定のメッセージのまま
    }
    throw new ApiError(response.status, message)
  }
  return response.json() as Promise<T>
}

export function searchPatients(params: PatientSearchParams) {
  return getJson<PagedResult<PatientListItem>>('/api/patients', params)
}

export function fetchConditions(limit = 100) {
  return getJson<ConditionSummary[]>('/api/conditions', { limit })
}
