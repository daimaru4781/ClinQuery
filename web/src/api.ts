// API の型と呼び出し。C# 側の Models/ と対応している。

import type { Criterion } from './criteria'

export type Gender = 'M' | 'F'

export type SortKey = 'age' | 'birthDate' | 'conditionCount' | 'lastEncounterAt'

export type PatientSearchRequest = {
  criteria: Criterion | null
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

/** 病名・検査項目・処方薬のプルダウン用 */
export type CodeSummary = {
  code: string
  description: string
  units: string | null
  patientCount: number
}

export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(path, init)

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

export function searchPatients(body: PatientSearchRequest) {
  return request<PagedResult<PatientListItem>>('/api/patients/search', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })
}

export const fetchConditions = () => request<CodeSummary[]>('/api/conditions?limit=200')
export const fetchObservationCodes = () => request<CodeSummary[]>('/api/observation-codes?limit=200')
export const fetchMedications = () => request<CodeSummary[]>('/api/medications?limit=200')
