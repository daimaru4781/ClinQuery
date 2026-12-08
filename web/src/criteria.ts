// 抽出条件の木。
//
// 画面では「編集用の形（EditorNode）」で持ち、検索するときに API に送る形（Criterion）に変換する。
//   - 編集用: React の key に使う id を持ち、入力欄の値は文字列のまま持つ（入力途中の "7." なども扱える）
//   - 送信用: C# の Models/Criteria.cs と同じ形。id は持たず、数値は number
// 検索条件の上限は C# の CriteriaValidator と合わせてある。

import type { Gender } from './api'

export const MAX_DEPTH = 4
export const MAX_NODES = 50

export type LogicalOperator = 'and' | 'or'
export type Comparator = 'gt' | 'gte' | 'lt' | 'lte' | 'eq'
export type CriterionType = 'group' | 'gender' | 'age' | 'condition' | 'observation' | 'medication'

export const comparatorLabels: Record<Comparator, string> = {
  gte: '以上',
  gt: 'より大きい',
  lte: '以下',
  lt: '未満',
  eq: 'と等しい',
}

export const typeLabels: Record<CriterionType, string> = {
  group: 'グループ',
  gender: '性別',
  age: '年齢',
  condition: '病名',
  observation: '検査値',
  medication: '処方薬',
}

// ---- 送信用（API に送る JSON） ----

export type Period = { from?: string; to?: string }

export type Criterion =
  | { type: 'group'; negate: boolean; operator: LogicalOperator; children: Criterion[] }
  | { type: 'gender'; negate: boolean; value: Gender }
  | { type: 'age'; negate: boolean; min?: number; max?: number }
  | { type: 'condition'; negate: boolean; code: string; period?: Period }
  | { type: 'observation'; negate: boolean; code: string; comparator: Comparator; value: number; period?: Period }
  | { type: 'medication'; negate: boolean; code: string; period?: Period }

// ---- 編集用 ----

type Base = { id: string; negate: boolean }

export type GroupNode = Base & { type: 'group'; operator: LogicalOperator; children: EditorNode[] }
export type GenderNode = Base & { type: 'gender'; value: Gender }
export type AgeNode = Base & { type: 'age'; min: string; max: string }
export type ConditionNode = Base & { type: 'condition'; code: string; from: string; to: string }
export type ObservationNode = Base & {
  type: 'observation'
  code: string
  comparator: Comparator
  value: string
  from: string
  to: string
}
export type MedicationNode = Base & { type: 'medication'; code: string; from: string; to: string }

export type EditorNode = GroupNode | GenderNode | AgeNode | ConditionNode | ObservationNode | MedicationNode

let lastId = 0
const newId = () => `n${++lastId}`

export function createNode(type: CriterionType): EditorNode {
  const base = { id: newId(), negate: false }
  switch (type) {
    case 'group':
      return { ...base, type, operator: 'and', children: [] }
    case 'gender':
      return { ...base, type, value: 'F' }
    case 'age':
      return { ...base, type, min: '', max: '' }
    case 'condition':
    case 'medication':
      return { ...base, type, code: '', from: '', to: '' }
    case 'observation':
      return { ...base, type, code: '', comparator: 'gte', value: '', from: '', to: '' }
  }
}

export const createRoot = (): GroupNode => createNode('group') as GroupNode

// ---- 木の操作（元の木は変えずに、新しい木を返す） ----

export function updateNode(root: GroupNode, id: string, update: (node: EditorNode) => EditorNode): GroupNode {
  const visit = (node: EditorNode): EditorNode => {
    if (node.id === id) return update(node)
    if (node.type === 'group') return { ...node, children: node.children.map(visit) }
    return node
  }
  return visit(root) as GroupNode
}

export function removeNode(root: GroupNode, id: string): GroupNode {
  const visit = (group: GroupNode): GroupNode => ({
    ...group,
    children: group.children
      .filter((child) => child.id !== id)
      .map((child) => (child.type === 'group' ? visit(child) : child)),
  })
  return visit(root)
}

export function addChild(root: GroupNode, groupId: string, child: EditorNode): GroupNode {
  return updateNode(root, groupId, (node) =>
    node.type === 'group' ? { ...node, children: [...node.children, child] } : node,
  )
}

export function countNodes(node: EditorNode): number {
  return node.type === 'group' ? 1 + node.children.reduce((sum, child) => sum + countNodes(child), 0) : 1
}

// ---- 入力チェック（サーバーでも同じ確認をする。ここでは早めに知らせるため） ----

/** 問題のある条件の id → メッセージ */
export type Problems = Map<string, string>

const isInteger = (s: string) => /^\d+$/.test(s)
const isNumber = (s: string) => s.trim() !== '' && Number.isFinite(Number(s))

function periodProblem(from: string, to: string): string | undefined {
  if (from && to && from > to) return '期間の開始日が終了日より後になっています'
  return undefined
}

export function findProblems(root: GroupNode): Problems {
  const problems: Problems = new Map()
  const add = (id: string, message: string) => problems.set(id, message)

  const visit = (node: EditorNode, depth: number) => {
    switch (node.type) {
      case 'group':
        if (depth > 1 && node.children.length === 0) add(node.id, '空のグループです。条件を追加するか削除してください')
        node.children.forEach((child) => visit(child, depth + 1))
        break
      case 'age': {
        if (node.min === '' && node.max === '') add(node.id, '下限か上限を入力してください')
        else if ((node.min && !isInteger(node.min)) || (node.max && !isInteger(node.max)))
          add(node.id, '年齢は整数で入力してください')
        else if (node.min && node.max && Number(node.min) > Number(node.max))
          add(node.id, '下限が上限より大きくなっています')
        break
      }
      case 'condition':
      case 'medication': {
        if (!node.code) add(node.id, `${typeLabels[node.type]}を選んでください`)
        const p = periodProblem(node.from, node.to)
        if (p) add(node.id, p)
        break
      }
      case 'observation': {
        if (!node.code) add(node.id, '検査項目を選んでください')
        else if (!isNumber(node.value)) add(node.id, '検査値を数値で入力してください')
        const p = periodProblem(node.from, node.to)
        if (p) add(node.id, p)
        break
      }
      case 'gender':
        break
    }
  }

  visit(root, 1)
  const total = countNodes(root)
  if (total > MAX_NODES) add(root.id, `条件が多すぎます（${total}件）。${MAX_NODES}件以下にしてください`)
  return problems
}

// ---- 編集用 → 送信用 ----

function toPeriod(from: string, to: string): Period | undefined {
  if (!from && !to) return undefined
  const period: Period = {}
  if (from) period.from = from
  if (to) period.to = to
  return period
}

export function toCriterion(node: EditorNode): Criterion {
  const { negate } = node
  switch (node.type) {
    case 'group':
      return { type: 'group', negate, operator: node.operator, children: node.children.map(toCriterion) }
    case 'gender':
      return { type: 'gender', negate, value: node.value }
    case 'age':
      return {
        type: 'age',
        negate,
        ...(node.min !== '' && { min: Number(node.min) }),
        ...(node.max !== '' && { max: Number(node.max) }),
      }
    case 'condition':
    case 'medication':
      return { type: node.type, negate, code: node.code, period: toPeriod(node.from, node.to) }
    case 'observation':
      return {
        type: 'observation',
        negate,
        code: node.code,
        comparator: node.comparator,
        value: Number(node.value),
        period: toPeriod(node.from, node.to),
      }
  }
}

// ---- 動作確認用のサンプル ----

/**
 * 「2型糖尿病で、2020年以降に HbA1c が 7.0% 以上になったことがあり、
 *   メトホルミンが処方されていない患者」
 * Synthea のデータに実際にあるコードを使っている。
 */
export function createSample(): GroupNode {
  const condition = { ...createNode('condition'), code: '44054006' } as ConditionNode
  const observation = {
    ...createNode('observation'),
    code: '4548-4',
    comparator: 'gte',
    value: '7.0',
    from: '2020-01-01',
  } as ObservationNode
  const medication = { ...createNode('medication'), code: '860975', negate: true } as MedicationNode
  return { ...createRoot(), children: [condition, observation, medication] }
}
