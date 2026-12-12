import { useQuery } from '@tanstack/react-query'
import { fetchConditions, fetchMedications, fetchObservationCodes, type CodeSummary, type Gender } from '../api'
import {
  comparatorLabels,
  type AgeNode,
  type Comparator,
  type ConditionNode,
  type EditorNode,
  type GenderNode,
  type GroupNode,
  type MedicationNode,
  type ObservationNode,
} from '../criteria'

type LeafNode = Exclude<EditorNode, GroupNode>

type Props = {
  node: LeafNode
  onChange: (node: LeafNode) => void
}

/** 条件の種類ごとの入力欄 */
export function CriterionFields({ node, onChange }: Props) {
  switch (node.type) {
    case 'gender':
      return <GenderFields node={node} onChange={onChange} />
    case 'age':
      return <AgeFields node={node} onChange={onChange} />
    case 'condition':
      return <CodeWithPeriodFields node={node} onChange={onChange} lookup="conditions" periodLabel="発症日" />
    case 'medication':
      return <CodeWithPeriodFields node={node} onChange={onChange} lookup="medications" periodLabel="処方開始日" />
    case 'observation':
      return <ObservationFields node={node} onChange={onChange} />
  }
}

function GenderFields({ node, onChange }: { node: GenderNode; onChange: (n: GenderNode) => void }) {
  return (
    <select value={node.value} onChange={(e) => onChange({ ...node, value: e.target.value as Gender })}>
      <option value="F">女性</option>
      <option value="M">男性</option>
    </select>
  )
}

function AgeFields({ node, onChange }: { node: AgeNode; onChange: (n: AgeNode) => void }) {
  return (
    <span className="inline">
      <input
        type="number"
        min={0}
        max={150}
        value={node.min}
        onChange={(e) => onChange({ ...node, min: e.target.value })}
        aria-label="年齢の下限"
        className="narrow"
      />
      <span>〜</span>
      <input
        type="number"
        min={0}
        max={150}
        value={node.max}
        onChange={(e) => onChange({ ...node, max: e.target.value })}
        aria-label="年齢の上限"
        className="narrow"
      />
      <span>歳</span>
    </span>
  )
}

// ---- コードを選ぶプルダウン ----

type Lookup = 'conditions' | 'medications' | 'observationCodes'

const lookups: Record<Lookup, { fetch: () => Promise<CodeSummary[]>; placeholder: string }> = {
  conditions: { fetch: fetchConditions, placeholder: '病名を選ぶ' },
  medications: { fetch: fetchMedications, placeholder: '処方薬を選ぶ' },
  observationCodes: { fetch: fetchObservationCodes, placeholder: '検査項目を選ぶ' },
}

/** 一覧の取得は React Query が条件をまたいでまとめてくれる（同じ一覧を何度も取りに行かない） */
function useLookup(lookup: Lookup) {
  return useQuery({ queryKey: ['lookup', lookup], queryFn: lookups[lookup].fetch, staleTime: 5 * 60_000 })
}

function CodeSelect({ lookup, value, onChange }: { lookup: Lookup; value: string; onChange: (code: string) => void }) {
  const { data, isPending, error } = useLookup(lookup)

  if (error) return <span className="error">一覧を取得できませんでした</span>

  // 一覧にないコード（サンプル条件など）が選ばれていても、消さずに表示する
  const known = data?.some((item) => item.code === value) ?? false

  return (
    <select className="code-select" value={value} onChange={(e) => onChange(e.target.value)} disabled={isPending}>
      <option value="">{isPending ? '読み込み中…' : lookups[lookup].placeholder}</option>
      {value && !known && !isPending && <option value={value}>{value}（データにないコード）</option>}
      {data?.map((item) => (
        <option key={item.code} value={item.code}>
          {item.description}（{item.patientCount.toLocaleString()}人）
        </option>
      ))}
    </select>
  )
}

function PeriodFields({
  label,
  from,
  to,
  onChange,
}: {
  label: string
  from: string
  to: string
  onChange: (period: { from: string; to: string }) => void
}) {
  return (
    <span className="inline period">
      <span className="muted">{label}</span>
      <input type="date" value={from} onChange={(e) => onChange({ from: e.target.value, to })} aria-label={`${label}の開始`} />
      <span>〜</span>
      <input type="date" value={to} onChange={(e) => onChange({ from, to: e.target.value })} aria-label={`${label}の終了`} />
    </span>
  )
}

function CodeWithPeriodFields<T extends ConditionNode | MedicationNode>({
  node,
  onChange,
  lookup,
  periodLabel,
}: {
  node: T
  onChange: (n: T) => void
  lookup: Lookup
  periodLabel: string
}) {
  return (
    <>
      <CodeSelect lookup={lookup} value={node.code} onChange={(code) => onChange({ ...node, code })} />
      <PeriodFields
        label={periodLabel}
        from={node.from}
        to={node.to}
        onChange={(period) => onChange({ ...node, ...period })}
      />
    </>
  )
}

function ObservationFields({ node, onChange }: { node: ObservationNode; onChange: (n: ObservationNode) => void }) {
  const { data } = useLookup('observationCodes')
  const units = data?.find((item) => item.code === node.code)?.units

  return (
    <>
      <CodeSelect lookup="observationCodes" value={node.code} onChange={(code) => onChange({ ...node, code })} />
      <span className="inline">
        <span>が</span>
        <input
          type="number"
          step="any"
          value={node.value}
          onChange={(e) => onChange({ ...node, value: e.target.value })}
          aria-label="検査値"
          className="narrow"
        />
        {units && <span className="muted">{units}</span>}
        <select
          value={node.comparator}
          onChange={(e) => onChange({ ...node, comparator: e.target.value as Comparator })}
          aria-label="比較の方法"
        >
          {(Object.keys(comparatorLabels) as Comparator[]).map((c) => (
            <option key={c} value={c}>
              {comparatorLabels[c]}
            </option>
          ))}
        </select>
      </span>
      <PeriodFields
        label="検査日"
        from={node.from}
        to={node.to}
        onChange={(period) => onChange({ ...node, ...period })}
      />
    </>
  )
}
