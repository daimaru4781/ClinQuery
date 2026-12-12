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

/** ASP.NET Core の ProblemDetails から、読めるメッセージを取り出す */
async function toApiError(response: Response): Promise<ApiError> {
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
  return new ApiError(response.status, message)
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(path, init)
  if (!response.ok) throw await toApiError(response)
  return response.json() as Promise<T>
}

const postJson = <T>(path: string, body: unknown) =>
  request<T>(path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })

export function searchPatients(body: PatientSearchRequest) {
  return postJson<PagedResult<PatientListItem>>('/api/patients/search', body)
}

// ---- 集計（段階5） ----

export type AgeBand = { from: number; female: number; male: number }
export type MonthlyCount = { month: string; patients: number; encounters: number }

export type PatientStats = {
  total: number
  female: number
  male: number
  medianAge: number | null
  ageBands: AgeBand[]
  monthly: MonthlyCount[]
}

export type HistogramBin = { from: number; to: number; count: number }

export type ObservationStats = {
  code: string
  description: string | null
  units: string | null
  patients: number
  min: number | null
  max: number | null
  median: number | null
  bins: HistogramBin[]
}

export const fetchStats = (criteria: Criterion | null) => postJson<PatientStats>('/api/patients/stats', { criteria })

export const fetchObservationStats = (criteria: Criterion | null, code: string) =>
  postJson<ObservationStats>('/api/patients/stats/observation', { criteria, code })

// ---- CSV 出力（段階5） ----

export type ExportColumn = 'id' | 'gender' | 'birthDate' | 'age' | 'conditionCount' | 'lastEncounterAt' | 'deathDate'

export type PatientExportRequest = {
  criteria: Criterion | null
  columns: ExportColumn[]
  sortBy?: SortKey
  sortDir?: 'asc' | 'desc'
}

/** CSV を受け取って、ブラウザのダウンロードとして保存する */
export async function downloadCsv(body: PatientExportRequest, fileName: string) {
  const response = await fetch('/api/patients/export', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })
  if (!response.ok) throw await toApiError(response)

  const url = URL.createObjectURL(await response.blob())
  const link = document.createElement('a')
  link.href = url
  link.download = fileName
  link.click()
  // クリックの処理が終わってから後片付けする
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}

export const fetchConditions = () => request<CodeSummary[]>('/api/conditions?limit=200')
export const fetchObservationCodes = () => request<CodeSummary[]>('/api/observation-codes?limit=200')
export const fetchMedications = () => request<CodeSummary[]>('/api/medications?limit=200')
