// 監査ログの表示用。操作の種類は API の Audit/AuditLog.cs（AuditActions）と同じ。

import { exportColumnLabels, type ExportColumn } from './api'
import { roleLabels, type Role } from './auth'
import { comparatorLabels, type Criterion, type Period } from './criteria'

export const actionLabels: Record<string, string> = {
  'auth.login': 'ログイン',
  'auth.logout': 'ログアウト',
  'auth.password_change': 'パスワード変更',
  'patients.search': '患者一覧の表示',
  'patients.export': 'CSV 出力',
  'stats.view': '集計の表示',
  'stats.observation': '検査値分布の表示',
  'users.create': '利用者の追加',
  'users.update': '利用者の変更',
  'users.password_reset': 'パスワード再設定',
  'audit.view': '監査ログの閲覧',
}

/** 個人単位のデータに触れた操作（一覧で目立たせる） */
export const sensitiveActions = new Set(['patients.search', 'patients.export'])

const loginFailureReasons: Record<string, string> = {
  unknown_user: '存在しないユーザー名',
  inactive: '無効になっている利用者',
  locked: 'ロック中',
  wrong_password: 'パスワードの誤り',
  wrong_password_now_locked: 'パスワードの誤り（この失敗でロック）',
}

// ---- 抽出条件を読める文章にする ----

type CodeKind = 'condition' | 'observation' | 'medication'

/** コードから表示名を引く。見つからなければ undefined（コードのまま出す） */
export type CodeNames = (kind: CodeKind, code: string) => string | undefined

function periodText(label: string, period?: Period) {
  if (!period?.from && !period?.to) return ''
  return `（${label} ${period?.from ?? ''}〜${period?.to ?? ''}）`
}

/**
 * 例：「病名『2型糖尿病』 かつ 検査『HbA1c』が 7 以上（検査日 2020-01-01〜） かつ 【除外】処方『メトホルミン』」
 */
export function describeCriterion(criterion: Criterion | null | undefined, names: CodeNames, nested = false): string {
  if (!criterion) return '条件なし（全員）'
  const quote = (kind: CodeKind, code: string) => `「${names(kind, code) ?? code}」`

  let text: string
  switch (criterion.type) {
    case 'group': {
      if (criterion.children.length === 0) {
        text = criterion.operator === 'and' ? '条件なし（全員）' : '空の OR グループ'
        break
      }
      const parts = criterion.children.map((child) => describeCriterion(child, names, true))
      text = parts.join(criterion.operator === 'and' ? ' かつ ' : ' または ')
      if (nested && parts.length > 1) text = `（${text}）`
      break
    }
    case 'gender':
      text = `性別：${criterion.value === 'F' ? '女性' : '男性'}`
      break
    case 'age':
      text =
        criterion.min !== undefined && criterion.max !== undefined
          ? `年齢 ${criterion.min}〜${criterion.max}歳`
          : criterion.min !== undefined
            ? `年齢 ${criterion.min}歳以上`
            : `年齢 ${criterion.max}歳以下`
      break
    case 'condition':
      text = `病名${quote('condition', criterion.code)}${periodText('発症日', criterion.period)}`
      break
    case 'observation':
      text = `検査${quote('observation', criterion.code)}が ${criterion.value} ${comparatorLabels[criterion.comparator]}${periodText('検査日', criterion.period)}`
      break
    case 'medication':
      text = `処方${quote('medication', criterion.code)}${periodText('処方開始日', criterion.period)}`
      break
  }
  return criterion.negate ? `【除外】${text}` : text
}

// ---- 1件の内容を短い文章にする ----

type Detail = Record<string, unknown>

const str = (v: unknown) => (typeof v === 'string' ? v : '')

export function describeDetail(action: string, detail: Detail | null, names: CodeNames): string {
  if (!detail) return ''
  const criteria = () => describeCriterion(detail.criteria as Criterion | null, names)

  switch (action) {
    case 'auth.login':
      return detail.reason ? `失敗の理由：${loginFailureReasons[str(detail.reason)] ?? str(detail.reason)}` : ''
    case 'patients.search':
      return `${criteria()}（${detail.page ?? 1}ページ目）`
    case 'patients.export': {
      const columns = (detail.columns as ExportColumn[] | undefined) ?? []
      const anonymization = describeAnonymization(detail.anonymization as Detail | null | undefined)
      const removed = typeof detail.removed === 'number' && detail.removed > 0 ? `（少人数のため ${detail.removed}人を除外）` : ''
      return `${criteria()} ／ 出力項目：${columns.map((c) => exportColumnLabels[c] ?? c).join('・')} ／ ${anonymization}${removed}`
    }
    case 'stats.view':
      return criteria()
    case 'stats.observation':
      return `${criteria()} ／ 検査：${names('observation', str(detail.code)) ?? str(detail.code)}`
    case 'users.create':
      return `${str(detail.target)}（${str(detail.displayName)}・${roleLabels[detail.role as Role] ?? str(detail.role)}）を追加`
    case 'users.update': {
      const before = (detail.before ?? {}) as Detail
      const after = (detail.after ?? {}) as Detail
      const changes: string[] = []
      if (before.displayName !== after.displayName) changes.push(`表示名 ${str(before.displayName)} → ${str(after.displayName)}`)
      if (before.role !== after.role)
        changes.push(`権限 ${roleLabels[before.role as Role] ?? ''} → ${roleLabels[after.role as Role] ?? ''}`)
      if (before.isActive !== after.isActive) changes.push(after.isActive ? '有効にした' : '無効にした')
      return `${str(detail.target)}：${changes.length > 0 ? changes.join('、') : '変更なし'}`
    }
    case 'users.password_reset':
      return `${str(detail.target)} のパスワードを再設定（${detail.via === 'command' ? 'サーバーのコマンドから' : '画面から'}）`
    case 'audit.view': {
      const f = (detail.filter ?? {}) as Detail
      const parts = [
        f.from || f.to ? `期間 ${str(f.from)}〜${str(f.to)}` : '',
        f.userName ? `利用者 ${str(f.userName)}` : '',
        f.action ? `操作 ${actionLabels[str(f.action)] ?? str(f.action)}` : '',
        f.failedOnly ? '失敗のみ' : '',
      ].filter(Boolean)
      return parts.length > 0 ? parts.join('、') : '絞り込みなし'
    }
    default:
      return ''
  }
}

const idModeLabels: Record<string, string> = { keep: 'IDそのまま', sequential: 'IDを連番に', pseudonym: 'IDを仮IDに' }
const dateLabels: Record<string, string> = { day: '', month: '日付は年月まで', year: '日付は年まで' }
const ageLabels: Record<string, string> = { exact: '', fiveYears: '年齢5歳刻み', tenYears: '年齢10歳刻み' }

function describeAnonymization(a: Detail | null | undefined): string {
  if (!a) return '匿名化なし'
  const parts = [
    a.idMode === 'pseudonym' ? `IDを仮IDに（提供先：${str(a.recipient)}）` : idModeLabels[str(a.idMode)],
    dateLabels[str(a.datePrecision)],
    ageLabels[str(a.ageGrouping)],
    typeof a.minGroupSize === 'number' ? `${a.minGroupSize}人未満を除外` : '',
  ].filter(Boolean)
  return parts.join('・')
}
