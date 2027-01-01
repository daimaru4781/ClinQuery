// API の型と呼び出し。C# 側の Models/ と対応している。

import type { Me, Role } from './auth'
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
  let message =
    response.status === 403
      ? 'この操作をする権限がありません。'
      : response.status === 401
        ? 'ログインの有効期限が切れました。もう一度ログインしてください。'
        : `API エラー（${response.status}）`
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

// ログインが切れた（401）ときに呼ぶ処理。main.tsx で、ログイン画面に戻す処理を登録する
let onUnauthorized: () => void = () => {}
export function setUnauthorizedHandler(handler: () => void) {
  onUnauthorized = handler
}

async function send(path: string, init?: RequestInit): Promise<Response> {
  const response = await fetch(path, init)
  // ログインそのものの失敗は、ログイン画面でメッセージを出すので除く
  if (response.status === 401 && path !== '/api/auth/login') onUnauthorized()
  if (!response.ok) throw await toApiError(response)
  return response
}

export async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await send(path, init)
  if (response.status === 204) return undefined as T
  return response.json() as Promise<T>
}

export const postJson = <T>(path: string, body: unknown) =>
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

/** CSV に出せる列と表示名。並びは API の PatientCsv.Columns と同じ */
export const exportColumnLabels: Record<ExportColumn, string> = {
  id: '患者ID',
  gender: '性別',
  birthDate: '生年月日',
  age: '年齢',
  conditionCount: '病名数',
  lastEncounterAt: '最終受診日',
  deathDate: '死亡日',
}

// 匿名化の設定（段階6-3）。API の Models/StatsModels.cs と同じ
export type IdMode = 'keep' | 'sequential' | 'pseudonym'
export type DatePrecision = 'day' | 'month' | 'year'
export type AgeGrouping = 'exact' | 'fiveYears' | 'tenYears'

export type ExportAnonymization = {
  idMode: IdMode
  recipient?: string
  datePrecision: DatePrecision
  ageGrouping: AgeGrouping
  /** 同じ属性の組み合わせの人がこの人数未満なら、その行を出力しない */
  minGroupSize?: number
}

export type PatientExportRequest = {
  criteria: Criterion | null
  columns: ExportColumn[]
  sortBy?: SortKey
  sortDir?: 'asc' | 'desc'
  anonymization?: ExportAnonymization
}

/** CSV を受け取って、ブラウザのダウンロードとして保存する。少人数のため除いた人数を返す */
export async function downloadCsv(body: PatientExportRequest, fileName: string): Promise<{ removed: number }> {
  const response = await send('/api/patients/export', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })

  const url = URL.createObjectURL(await response.blob())
  const link = document.createElement('a')
  link.href = url
  link.download = fileName
  link.click()
  // クリックの処理が終わってから後片付けする
  setTimeout(() => URL.revokeObjectURL(url), 1000)

  return { removed: Number(response.headers.get('X-Removed-Count') ?? 0) }
}

export const fetchConditions = () => request<CodeSummary[]>('/api/conditions?limit=200')
export const fetchObservationCodes = () => request<CodeSummary[]>('/api/observation-codes?limit=200')
export const fetchMedications = () => request<CodeSummary[]>('/api/medications?limit=200')
export const fetchConditionsByCodes = (codes: string[]) =>
  request<CodeSummary[]>(`/api/conditions?codes=${encodeURIComponent(codes.join(','))}`)
export const fetchObservationCodesByCodes = (codes: string[]) =>
  request<CodeSummary[]>(`/api/observation-codes?codes=${encodeURIComponent(codes.join(','))}`)
export const fetchMedicationsByCodes = (codes: string[]) =>
  request<CodeSummary[]>(`/api/medications?codes=${encodeURIComponent(codes.join(','))}`)

// ---- ログイン（段階6） ----

/** ログインしていなければ null */
export async function fetchMe(): Promise<Me | null> {
  const response = await fetch('/api/auth/me')
  if (response.status === 401) return null
  if (!response.ok) throw await toApiError(response)
  return response.json() as Promise<Me>
}

export const login = (userName: string, password: string) => postJson<Me>('/api/auth/login', { userName, password })

export const logout = () => postJson<void>('/api/auth/logout', {})

export const changePassword = (currentPassword: string, newPassword: string) =>
  postJson<Me>('/api/auth/password', { currentPassword, newPassword })

// ---- 利用者の管理（段階6・管理者だけ） ----

export type UserSummary = {
  id: number
  userName: string
  displayName: string
  role: Role
  isActive: boolean
  mustChangePassword: boolean
  lockedUntil: string | null
  lastLoginAt: string | null
  createdAt: string
}

export const fetchUsers = () => request<UserSummary[]>('/api/users')

export const createUser = (body: { userName: string; displayName: string; role: Role; password: string }) =>
  postJson<UserSummary>('/api/users', body)

export const updateUser = (id: number, body: { displayName: string; role: Role; isActive: boolean }) =>
  request<UserSummary>(`/api/users/${id}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })

export const resetPassword = (id: number, password: string) =>
  postJson<void>(`/api/users/${id}/password`, { password })

// ---- 監査ログ（段階6-2・管理者だけ） ----

export type AuditLogEntry = {
  id: number
  occurredAt: string
  userId: number | null
  userName: string
  action: string
  succeeded: boolean
  resultCount: number | null
  ipAddress: string | null
  detail: Record<string, unknown> | null
}

export type AuditLogFilter = {
  from?: string
  to?: string
  userName?: string
  action?: string
  failedOnly?: boolean
  page: number
  pageSize: number
}

export function fetchAuditLogs(filter: AuditLogFilter) {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(filter)) {
    if (value !== undefined && value !== '' && value !== false) params.set(key, String(value))
  }
  return request<PagedResult<AuditLogEntry>>(`/api/audit-logs?${params}`)
}
