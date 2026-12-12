import { useQuery } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import {
  Bar,
  BarChart,
  CartesianGrid,
  Legend,
  Line,
  LineChart,
  ReferenceLine,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts'
import { fetchObservationStats, fetchStats, type AgeBand, type MonthlyCount } from '../api'
import type { Criterion } from '../criteria'
import { useLookup } from '../lookups'
import { CodeSelect } from './CriterionFields'

// グラフの色。女性・男性はどのグラフでも同じ色にする（色は人ではなく属性についてくる）。
// 2色は色覚の多様性に配慮して検証済みの組み合わせ（dataviz の既定パレットの1番・2番）。
const colors = {
  female: '#257de0',
  male: '#f47230',
  single: '#0b6e70', // 系列が1つのグラフはアプリの基本色
  grid: '#e6e8eb',
  axis: '#667085',
}

const axisProps = {
  stroke: colors.axis,
  tick: { fill: colors.axis, fontSize: 12 },
  tickLine: false,
  axisLine: { stroke: colors.grid },
} as const

const fmt = (n: number, digits = 0, minDigits = 0) =>
  n.toLocaleString('ja-JP', { minimumFractionDigits: Math.min(minDigits, digits), maximumFractionDigits: digits })

/** ヒストグラムの区切り幅の小数の桁数（0.2 なら 1、0.25 なら 2、5 なら 0）。目盛りの表記をそろえるため */
const binDigits = (bins: { from: number; to: number }[]) => {
  if (bins.length === 0) return 0
  // 引き算の誤差（0.20000000000000018 など）を丸めてから数える
  const width = String(+(bins[0].to - bins[0].from).toFixed(6))
  const point = width.indexOf('.')
  return point < 0 ? 0 : Math.min(4, width.length - point - 1)
}

const ageLabel = (from: number) => (from >= 90 ? '90歳以上' : `${from}〜${from + 9}歳`)

type Props = { criteria: Criterion | null }

export function StatsPanel({ criteria }: Props) {
  const { data, error, isPending } = useQuery({
    queryKey: ['stats', criteria],
    queryFn: () => fetchStats(criteria),
  })

  if (error) return <p className="error">{error.message}</p>
  if (isPending) return <p className="muted">集計中…</p>
  if (data.total === 0) return <p className="muted">該当する患者がいないため、集計できません。</p>

  const share = (n: number) => `${fmt((n / data.total) * 100, 1)}%`

  return (
    <div className="stats">
      <div className="stat-tiles">
        <StatTile label="該当人数" value={`${fmt(data.total)}人`} />
        <StatTile label="女性" value={`${fmt(data.female)}人`} note={share(data.female)} />
        <StatTile label="男性" value={`${fmt(data.male)}人`} note={share(data.male)} />
        <StatTile label="年齢の中央値" value={data.medianAge === null ? '—' : `${fmt(data.medianAge, 1)}歳`} />
      </div>

      <ChartCard title="年代別の人数" note="死亡者は死亡時の年齢" table={<AgeTable bands={data.ageBands} />}>
        <AgeChart bands={data.ageBands} />
      </ChartCard>

      <ChartCard
        title="月別の受診患者数"
        note="データ中の最新の受診月までの36か月。同じ月に何度受診しても1人と数える"
        table={<MonthlyTable months={data.monthly} />}
      >
        <MonthlyChart months={data.monthly} />
      </ChartCard>

      <ObservationCard criteria={criteria} />
    </div>
  )
}

function StatTile({ label, value, note }: { label: string; value: string; note?: string }) {
  return (
    <div className="stat-tile">
      <div className="stat-label">{label}</div>
      <div className="stat-value">{value}</div>
      {note && <div className="stat-note">{note}</div>}
    </div>
  )
}

function ChartCard({
  title,
  note,
  controls,
  table,
  children,
}: {
  title: string
  note?: string
  controls?: ReactNode
  table?: ReactNode
  children: ReactNode
}) {
  return (
    <section className="chart-card">
      <div className="chart-header">
        <div>
          <h3>{title}</h3>
          {note && <p className="muted chart-note">{note}</p>}
        </div>
        {controls}
      </div>
      {children}
      {table && (
        <details className="chart-table">
          <summary>表で見る</summary>
          {table}
        </details>
      )}
    </section>
  )
}

// ---- ツールチップ（グラフにマウスを乗せたときの表示） ----

function TooltipBox({ title, rows }: { title: string; rows: { label: string; value: string; color?: string }[] }) {
  return (
    <div className="chart-tooltip">
      <div className="chart-tooltip-title">{title}</div>
      {rows.map((row) => (
        <div key={row.label} className="chart-tooltip-row">
          {row.color && <span className="swatch" style={{ background: row.color }} />}
          <span>{row.label}</span>
          <strong>{row.value}</strong>
        </div>
      ))}
    </div>
  )
}

// ---- 年代別（女性・男性を並べた棒グラフ） ----

function AgeChart({ bands }: { bands: AgeBand[] }) {
  const data = bands.map((b) => ({ ...b, label: ageLabel(b.from) }))

  return (
    <ResponsiveContainer width="100%" height={260}>
      <BarChart data={data} barGap={2} barCategoryGap="22%" margin={{ top: 8, right: 8, bottom: 0, left: -12 }}>
        <CartesianGrid vertical={false} stroke={colors.grid} />
        <XAxis dataKey="label" {...axisProps} interval={0} tick={{ ...axisProps.tick, fontSize: 11 }} />
        <YAxis {...axisProps} allowDecimals={false} />
        <Tooltip
          cursor={{ fill: '#f2f4f7' }}
          content={({ active, payload }) => {
            const band = payload?.[0]?.payload as (AgeBand & { label: string }) | undefined
            if (!active || !band) return null
            return (
              <TooltipBox
                title={band.label}
                rows={[
                  { label: '女性', value: `${fmt(band.female)}人`, color: colors.female },
                  { label: '男性', value: `${fmt(band.male)}人`, color: colors.male },
                ]}
              />
            )
          }}
        />
        <Legend iconType="circle" iconSize={8} wrapperStyle={{ fontSize: 12, color: colors.axis }} />
        <Bar dataKey="female" name="女性" fill={colors.female} radius={[4, 4, 0, 0]} maxBarSize={22} />
        <Bar dataKey="male" name="男性" fill={colors.male} radius={[4, 4, 0, 0]} maxBarSize={22} />
      </BarChart>
    </ResponsiveContainer>
  )
}

function AgeTable({ bands }: { bands: AgeBand[] }) {
  return (
    <table>
      <thead>
        <tr>
          <th>年代</th>
          <th className="num">女性</th>
          <th className="num">男性</th>
          <th className="num">計</th>
        </tr>
      </thead>
      <tbody>
        {bands.map((b) => (
          <tr key={b.from}>
            <td>{ageLabel(b.from)}</td>
            <td className="num">{fmt(b.female)}</td>
            <td className="num">{fmt(b.male)}</td>
            <td className="num">{fmt(b.female + b.male)}</td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}

// ---- 月別（折れ線グラフ） ----

const monthLabel = (month: string) => month.replace('-', '/')

function MonthlyChart({ months }: { months: MonthlyCount[] }) {
  if (months.length === 0) return <p className="muted">受診のデータがありません。</p>

  return (
    <ResponsiveContainer width="100%" height={240}>
      <LineChart data={months} margin={{ top: 8, right: 16, bottom: 0, left: -12 }}>
        <CartesianGrid vertical={false} stroke={colors.grid} />
        <XAxis dataKey="month" {...axisProps} tickFormatter={monthLabel} minTickGap={24} />
        <YAxis {...axisProps} allowDecimals={false} />
        <Tooltip
          cursor={{ stroke: colors.axis, strokeDasharray: '3 3' }}
          content={({ active, payload }) => {
            const m = payload?.[0]?.payload as MonthlyCount | undefined
            if (!active || !m) return null
            return (
              <TooltipBox
                title={monthLabel(m.month)}
                rows={[
                  { label: '受診患者数', value: `${fmt(m.patients)}人`, color: colors.single },
                  { label: '受診回数', value: `${fmt(m.encounters)}回` },
                ]}
              />
            )
          }}
        />
        <Line
          type="linear"
          dataKey="patients"
          name="受診患者数"
          stroke={colors.single}
          strokeWidth={2}
          dot={false}
          activeDot={{ r: 5, stroke: '#fff', strokeWidth: 2 }}
        />
      </LineChart>
    </ResponsiveContainer>
  )
}

function MonthlyTable({ months }: { months: MonthlyCount[] }) {
  return (
    <table>
      <thead>
        <tr>
          <th>月</th>
          <th className="num">受診患者数</th>
          <th className="num">受診回数</th>
        </tr>
      </thead>
      <tbody>
        {months.map((m) => (
          <tr key={m.month}>
            <td>{monthLabel(m.month)}</td>
            <td className="num">{fmt(m.patients)}</td>
            <td className="num">{fmt(m.encounters)}</td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}

// ---- 検査値の分布（ヒストグラム） ----

function ObservationCard({ criteria }: { criteria: Criterion | null }) {
  const [selected, setSelected] = useState('')
  const codes = useLookup('observationCodes')
  // まだ選んでいなければ、データの多い検査項目を最初に表示する
  const code = selected || codes.data?.[0]?.code || ''

  const { data, error, isPending } = useQuery({
    queryKey: ['observationStats', criteria, code],
    queryFn: () => fetchObservationStats(criteria, code),
    enabled: code !== '',
  })

  const units = data?.units ? ` ${data.units}` : ''
  const digits = data ? binDigits(data.bins) : 0
  const value = (n: number | null) => (n === null ? '—' : `${fmt(n, Math.max(digits, 2), digits)}${units}`)

  return (
    <ChartCard
      title="検査値の分布"
      note="抽出した患者それぞれの、いちばん新しい値"
      controls={<CodeSelect lookup="observationCodes" value={code} onChange={setSelected} />}
      table={data && data.bins.length > 0 && <HistogramTable bins={data.bins} units={units} digits={digits} />}
    >
      {error && <p className="error">{error.message}</p>}
      {code !== '' && isPending && <p className="muted">集計中…</p>}
      {data && data.patients === 0 && <p className="muted">抽出した患者には、この検査の数値がありません。</p>}
      {data && data.patients > 0 && (
        <>
          <p className="chart-summary">
            {fmt(data.patients)}人 ・ 中央値 <strong>{value(data.median)}</strong> ・ 最小 {value(data.min)} ・ 最大{' '}
            {value(data.max)}
          </p>
          <Histogram bins={data.bins} median={data.median} units={units} digits={digits} />
        </>
      )}
    </ChartCard>
  )
}

type BinsProps = { bins: { from: number; to: number; count: number }[]; units: string; digits: number }

function Histogram({ bins, median, units, digits }: BinsProps & { median: number | null }) {
  const label = (n: number) => fmt(n, digits, digits)
  const data = bins.map((b) => ({ ...b, label: label(b.from) }))
  // 中央値が入っている棒に目印を付ける（最後の棒は上端の値も含む）
  const medianBin =
    median === null
      ? undefined
      : data.find((b, i) => median >= b.from && (median < b.to || i === data.length - 1))

  return (
    <ResponsiveContainer width="100%" height={240}>
      <BarChart data={data} barCategoryGap={2} margin={{ top: 20, right: 8, bottom: 0, left: -12 }}>
        <CartesianGrid vertical={false} stroke={colors.grid} />
        <XAxis dataKey="label" {...axisProps} minTickGap={16} />
        <YAxis {...axisProps} allowDecimals={false} />
        <Tooltip
          cursor={{ fill: '#f2f4f7' }}
          content={({ active, payload }) => {
            const b = payload?.[0]?.payload as { from: number; to: number; count: number } | undefined
            if (!active || !b) return null
            return (
              <TooltipBox
                title={`${label(b.from)} 以上 ${label(b.to)} 未満${units}`}
                rows={[{ label: '人数', value: `${fmt(b.count)}人`, color: colors.single }]}
              />
            )
          }}
        />
        {medianBin && (
          <ReferenceLine
            x={medianBin.label}
            stroke={colors.axis}
            strokeDasharray="4 3"
            label={{ value: '中央値', position: 'top', fill: colors.axis, fontSize: 11 }}
          />
        )}
        <Bar dataKey="count" name="人数" fill={colors.single} radius={[4, 4, 0, 0]} />
      </BarChart>
    </ResponsiveContainer>
  )
}

function HistogramTable({ bins, units, digits }: BinsProps) {
  const label = (n: number) => fmt(n, digits, digits)
  return (
    <table>
      <thead>
        <tr>
          <th>範囲{units && `（${units.trim()}）`}</th>
          <th className="num">人数</th>
        </tr>
      </thead>
      <tbody>
        {bins.map((b) => (
          <tr key={b.from}>
            <td>
              {label(b.from)} 以上 {label(b.to)} 未満
            </td>
            <td className="num">{fmt(b.count)}</td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}
