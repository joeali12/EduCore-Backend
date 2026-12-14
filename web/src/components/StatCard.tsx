export function StatCard({ label, value, detail, icon }: { label: string; value: string; detail: string; icon: string }) {
  return <article className="stat-card"><div className="stat-card-top"><span className="muted">{label}</span><span className="stat-icon ms" aria-hidden="true">{icon}</span></div><b className="stat-value">{value}</b><span className="muted small-text">{detail}</span></article>;
}
