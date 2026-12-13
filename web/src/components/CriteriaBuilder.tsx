import { useState } from 'react'
import {
  addChild,
  createNode,
  MAX_DEPTH,
  removeNode,
  typeLabels,
  updateNode,
  type CriterionType,
  type EditorNode,
  type GroupNode,
  type Problems,
} from '../criteria'
import { CriterionFields } from './CriterionFields'

type Props = {
  root: GroupNode
  problems: Problems
  onChange: (root: GroupNode) => void
}

// 木の操作をまとめて子に渡す（props のバケツリレーを1つにする）
type Actions = {
  update: (id: string, update: (node: EditorNode) => EditorNode) => void
  remove: (id: string) => void
  add: (groupId: string, type: CriterionType) => void
}

export function CriteriaBuilder({ root, problems, onChange }: Props) {
  const actions: Actions = {
    update: (id, update) => onChange(updateNode(root, id, update)),
    remove: (id) => onChange(removeNode(root, id)),
    add: (groupId, type) => onChange(addChild(root, groupId, createNode(type))),
  }

  return <GroupEditor group={root} depth={1} problems={problems} actions={actions} />
}

type GroupProps = {
  group: GroupNode
  depth: number
  problems: Problems
  actions: Actions
}

function GroupEditor({ group, depth, problems, actions }: GroupProps) {
  const isRoot = depth === 1
  const problem = problems.get(group.id)

  return (
    <div className={`group depth-${depth}${problem ? ' has-problem' : ''}`}>
      <div className="group-header">
        <select
          value={group.operator}
          onChange={(e) =>
            actions.update(group.id, (n) => ({ ...n, operator: e.target.value }) as GroupNode)
          }
          aria-label="条件のつなぎ方"
        >
          <option value="and">すべて満たす（AND）</option>
          <option value="or">いずれかを満たす（OR）</option>
        </select>
        {!isRoot && (
          <>
            <NegateToggle node={group} label="このグループに当てはまらない" actions={actions} />
            <RemoveButton id={group.id} actions={actions} />
          </>
        )}
      </div>

      {group.children.length === 0 && (
        <p className="muted empty">
          {isRoot ? '条件がありません（全員が対象になります）' : 'このグループには条件がありません'}
        </p>
      )}

      <ul className="children">
        {group.children.map((child) => (
          <li key={child.id}>
            {child.type === 'group' ? (
              <GroupEditor group={child} depth={depth + 1} problems={problems} actions={actions} />
            ) : (
              <LeafEditor node={child} problem={problems.get(child.id)} actions={actions} />
            )}
          </li>
        ))}
      </ul>

      {problem && <p className="error problem">{problem}</p>}

      <AddMenu canAddGroup={depth < MAX_DEPTH} onAdd={(type) => actions.add(group.id, type)} />
    </div>
  )
}

type LeafProps = {
  node: Exclude<EditorNode, GroupNode>
  problem: string | undefined
  actions: Actions
}

function LeafEditor({ node, problem, actions }: LeafProps) {
  return (
    <div className={`leaf${node.negate ? ' negated' : ''}${problem ? ' has-problem' : ''}`}>
      <div className="leaf-row">
        <span className="type-chip">{typeLabels[node.type]}</span>
        <div className="leaf-fields">
          <CriterionFields node={node} onChange={(next) => actions.update(node.id, () => next)} />
        </div>
        <NegateToggle node={node} label="除外" actions={actions} />
        <RemoveButton id={node.id} actions={actions} />
      </div>
      {problem && <p className="error problem">{problem}</p>}
    </div>
  )
}

function NegateToggle({ node, label, actions }: { node: EditorNode; label: string; actions: Actions }) {
  return (
    <label className="negate" title="チェックすると「この条件に当てはまらない患者」を抽出します">
      <input
        type="checkbox"
        checked={node.negate}
        onChange={(e) => actions.update(node.id, (n) => ({ ...n, negate: e.target.checked }))}
      />
      {label}
    </label>
  )
}

function RemoveButton({ id, actions }: { id: string; actions: Actions }) {
  return (
    <button type="button" className="icon" onClick={() => actions.remove(id)} aria-label="この条件を削除">
      ×
    </button>
  )
}

const leafTypes: CriterionType[] = ['condition', 'observation', 'medication', 'gender', 'age']

function AddMenu({ canAddGroup, onAdd }: { canAddGroup: boolean; onAdd: (type: CriterionType) => void }) {
  // 選んだらすぐ追加して、表示は「＋ 条件を追加」に戻す
  const [value, setValue] = useState('')

  return (
    <div className="add-menu">
      <select
        value={value}
        onChange={(e) => {
          const type = e.target.value as CriterionType
          if (type) onAdd(type)
          setValue('')
        }}
        aria-label="条件を追加"
      >
        <option value="">＋ 条件を追加…</option>
        {leafTypes.map((type) => (
          <option key={type} value={type}>
            {typeLabels[type]}
          </option>
        ))}
      </select>
      {canAddGroup && (
        <button type="button" className="secondary small" onClick={() => onAdd('group')}>
          ＋ グループ（AND / OR）
        </button>
      )}
    </div>
  )
}
