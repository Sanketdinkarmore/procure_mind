import type { ReactNode } from 'react'

export type Point = { label: string; value: number }

const palette = ['#0284c7', '#0d9488', '#f59e0b', '#6366f1', '#e11d48']

function compact(value: number) {
  return new Intl.NumberFormat('en-IN', {
    notation: Math.abs(value) >= 10_000 ? 'compact' : 'standard',
    maximumFractionDigits: 1,
  }).format(value)
}

export function ChartCard({
  title,
  description,
  note,
  action,
  children,
}: {
  title: string
  description?: string
  note?: ReactNode
  action?: ReactNode
  children: ReactNode
}) {
  return (
    <section className="flex flex-col rounded-2xl border border-slate-200 bg-white/80 p-5">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div>
          <h2 className="text-sm font-semibold text-slate-900">{title}</h2>
          {description ? <p className="mt-0.5 text-xs text-slate-500">{description}</p> : null}
        </div>
        {action}
      </div>
      <div className="mt-4 flex-1">{children}</div>
      {note ? (
        <p className="mt-4 border-t border-slate-100 pt-3 text-xs text-slate-500">{note}</p>
      ) : null}
    </section>
  )
}

/** Horizontal bars: readable for long labels and small screens. */
export function BarList({
  points,
  format = compact,
  accent = 'bg-sky-600',
  emptyLabel = 'No data in this range.',
}: {
  points: Point[]
  format?: (value: number) => string
  accent?: string
  emptyLabel?: string
}) {
  if (points.length === 0) {
    return <p className="text-sm text-slate-500">{emptyLabel}</p>
  }

  const max = Math.max(...points.map((point) => Math.abs(point.value)), 1)

  return (
    <ul className="space-y-2.5">
      {points.map((point) => (
        <li key={point.label}>
          <div className="flex items-baseline justify-between gap-3 text-sm">
            <span className="truncate text-slate-700" title={point.label}>
              {point.label}
            </span>
            <span className="shrink-0 font-medium tabular-nums text-slate-900">
              {format(point.value)}
            </span>
          </div>
          <div className="mt-1 h-2 overflow-hidden rounded-full bg-slate-100">
            <div
              className={`h-full rounded-full ${accent}`}
              style={{ width: `${Math.max((Math.abs(point.value) / max) * 100, 1.5)}%` }}
            />
          </div>
        </li>
      ))}
    </ul>
  )
}

export type Series = {
  name: string
  values: number[]
  color?: string
}

/**
 * Multi-series chart: lines for three or more points, grouped bars for one or two,
 * because a line through a single point is not readable.
 */
export function TrendChart({
  labels,
  series,
  format = compact,
}: {
  labels: string[]
  series: Series[]
  format?: (value: number) => string
}) {
  if (labels.length === 0 || series.every((item) => item.values.length === 0)) {
    return <p className="text-sm text-slate-500">No data in this range.</p>
  }

  const width = 640
  const height = 220
  const padding = { top: 24, right: 16, bottom: 28, left: 56 }
  const plotWidth = width - padding.left - padding.right
  const plotHeight = height - padding.top - padding.bottom
  const baseline = padding.top + plotHeight
  const asBars = labels.length <= 2

  const max = Math.max(
    ...series.flatMap((item) => item.values.map((value) => Math.abs(value))),
    1,
  )

  const x = (index: number) =>
    labels.length === 1
      ? padding.left + plotWidth / 2
      : padding.left + (index / (labels.length - 1)) * plotWidth
  const y = (value: number) => baseline - (value / max) * plotHeight

  const ticks = [0, 0.25, 0.5, 0.75, 1].map((fraction) => ({
    value: max * fraction,
    y: baseline - fraction * plotHeight,
  }))

  const labelStep = Math.max(1, Math.ceil(labels.length / 6))
  const groupWidth = plotWidth / Math.max(labels.length, 1)
  const groupCentre = (index: number) => padding.left + groupWidth * (index + 0.5)
  const barWidth = Math.min(32, (groupWidth - 40) / Math.max(series.length, 1))
  const groupBarsWidth = barWidth * series.length + 6 * (series.length - 1)

  return (
    <figure className="w-full">
      <svg
        role="img"
        aria-label={`${asBars ? 'Bars' : 'Trend'} of ${series.map((item) => item.name).join(', ')}`}
        viewBox={`0 0 ${width} ${height}`}
        className="h-56 w-full"
      >
        {ticks.map((tick) => (
          <g key={tick.value}>
            <line
              x1={padding.left}
              x2={width - padding.right}
              y1={tick.y}
              y2={tick.y}
              stroke={tick.value === 0 ? '#cbd5e1' : '#e2e8f0'}
              strokeDasharray={tick.value === 0 ? undefined : '4 4'}
            />
            <text x={padding.left - 8} y={tick.y + 4} textAnchor="end" fontSize="10" fill="#64748b">
              {format(tick.value)}
            </text>
          </g>
        ))}

        {asBars
          ? series.map((item, seriesIndex) => {
              const color = item.color ?? palette[seriesIndex % palette.length]

              return (
                <g key={item.name}>
                  {item.values.map((value, index) => {
                    const start = groupCentre(index) - groupBarsWidth / 2
                    const barX = start + seriesIndex * (barWidth + 6)
                    const barY = y(value)
                    return (
                      <g key={index}>
                        <rect
                          x={barX}
                          y={barY}
                          width={barWidth}
                          height={Math.max(baseline - barY, 1)}
                          rx={3}
                          fill={color}
                        >
                          <title>{`${labels[index]} · ${item.name}: ${format(value)}`}</title>
                        </rect>
                        <text
                          x={barX + barWidth / 2}
                          y={barY - 6}
                          textAnchor="middle"
                          fontSize="9"
                          fill="#475569"
                        >
                          {format(value)}
                        </text>
                      </g>
                    )
                  })}
                </g>
              )
            })
          : series.map((item, seriesIndex) => {
              const color = item.color ?? palette[seriesIndex % palette.length]
              const path = item.values
                .map((value, index) => `${index === 0 ? 'M' : 'L'} ${x(index)} ${y(value)}`)
                .join(' ')

              return (
                <g key={item.name}>
                  {seriesIndex === 0 ? (
                    <path
                      d={`${path} L ${x(item.values.length - 1)} ${baseline} L ${x(0)} ${baseline} Z`}
                      fill={color}
                      opacity={0.1}
                    />
                  ) : null}
                  <path d={path} fill="none" stroke={color} strokeWidth={2} strokeLinejoin="round" />
                  {item.values.map((value, index) => (
                    <circle key={index} cx={x(index)} cy={y(value)} r={2.5} fill={color}>
                      <title>{`${labels[index]} · ${item.name}: ${format(value)}`}</title>
                    </circle>
                  ))}
                </g>
              )
            })}

        {labels.map((label, index) =>
          index % labelStep === 0 || index === labels.length - 1 ? (
            <text
              key={label}
              x={asBars ? groupCentre(index) : x(index)}
              y={height - 8}
              textAnchor="middle"
              fontSize="10"
              fill="#64748b"
            >
              {label}
            </text>
          ) : null,
        )}
      </svg>

      <figcaption className="mt-2 flex flex-wrap gap-4 text-xs text-slate-600">
        {series.map((item, index) => (
          <span key={item.name} className="inline-flex items-center gap-1.5">
            <span
              className="h-2 w-2 rounded-full"
              style={{ backgroundColor: item.color ?? palette[index % palette.length] }}
            />
            {item.name}
          </span>
        ))}
      </figcaption>
    </figure>
  )
}

export function StatTiles({
  tiles,
}: {
  tiles: { label: string; value: string; hint?: string }[]
}) {
  return (
    <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
      {tiles.map((tile) => (
        <div key={tile.label} className="rounded-2xl border border-slate-200 bg-white/80 p-4">
          <p className="text-xs font-medium uppercase tracking-wide text-slate-500">{tile.label}</p>
          <p className="mt-1 text-xl font-semibold tabular-nums text-slate-900">{tile.value}</p>
          {tile.hint ? <p className="mt-1 text-xs text-slate-500">{tile.hint}</p> : null}
        </div>
      ))}
    </div>
  )
}
