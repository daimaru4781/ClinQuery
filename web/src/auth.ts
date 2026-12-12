import type { QueryClient } from '@tanstack/react-query'

// ログインと権限。できることの判定は API の Auth/Roles.cs と同じにしてある。
// 画面での出し分けは使いやすさのため。実際に守っているのは API 側の権限チェック。

export type Role = 'viewer' | 'extractor' | 'admin'

export type Me = {
  userName: string
  displayName: string
  role: Role
  mustChangePassword: boolean
}

export const roleLabels: Record<Role, string> = {
  viewer: '閲覧者',
  extractor: '抽出担当',
  admin: '管理者',
}

export const roleDescriptions: Record<Role, string> = {
  viewer: '集計グラフだけを見られます',
  extractor: '患者一覧と CSV 出力もできます',
  admin: '利用者の管理もできます',
}

export const canViewPatients = (role: Role) => role === 'extractor' || role === 'admin'
export const canManageUsers = (role: Role) => role === 'admin'
export const canViewAuditLogs = (role: Role) => role === 'admin'

/** パスワードの決まり（API の AccountRules と同じ。最終的な確認は API が行う） */
export const MIN_PASSWORD_LENGTH = 12

/**
 * ログアウトした・ログインが切れたときの後片付け。前の人の検索結果などを残さず、ログイン画面に戻す。
 * （queryClient.clear() は画面が見ている「me」まで外してしまい、画面が切り替わらないので使わない）
 */
export function endSession(queryClient: QueryClient) {
  queryClient.setQueryData(['me'], null)
  queryClient.removeQueries({ predicate: (query) => query.queryKey[0] !== 'me' })
}
