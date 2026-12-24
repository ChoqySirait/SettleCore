interface SkeletonBlockProps {
  rows?: number;
}

export function SkeletonTable({ rows = 5 }: SkeletonBlockProps) {
  return (
    <div className="rounded-md border border-zinc-200 bg-white overflow-hidden">
      <div className="border-b border-zinc-200 px-4 py-3 flex items-center justify-between">
        <div className="h-3 w-40 rounded bg-zinc-100 animate-pulse" />
        <div className="h-3 w-20 rounded bg-zinc-100 animate-pulse" />
      </div>
      <div className="divide-y divide-zinc-100 p-3 space-y-2.5">
        {Array.from({ length: rows }).map((_, idx) => (
          <div key={idx} className="flex items-center justify-between gap-4 pt-2 first:pt-0">
            <div className="h-3 w-32 rounded bg-zinc-100 animate-pulse" />
            <div className="h-3 w-24 rounded bg-zinc-100 animate-pulse" />
            <div className="h-3 w-28 rounded bg-zinc-100 animate-pulse" />
            <div className="h-3 w-20 rounded bg-zinc-100 animate-pulse" />
          </div>
        ))}
      </div>
    </div>
  );
}

export function SkeletonMetricStrip() {
  return (
    <div className="grid grid-cols-2 lg:grid-cols-4 divide-y lg:divide-y-0 lg:divide-x divide-zinc-200 border border-zinc-200 rounded-md bg-white">
      {Array.from({ length: 4 }).map((_, idx) => (
        <div key={idx} className="p-4 space-y-2">
          <div className="h-2.5 w-24 rounded bg-zinc-100 animate-pulse" />
          <div className="h-6 w-32 rounded bg-zinc-100 animate-pulse" />
          <div className="h-2.5 w-28 rounded bg-zinc-100 animate-pulse" />
        </div>
      ))}
    </div>
  );
}
