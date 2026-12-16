import type { CSSProperties } from "react";
import { EduCoreLogoArtwork } from "./EduCoreLogo";

const confetti = Array.from({ length: 96 }, (_, index) => ({
  id: index,
  drift: `${Math.cos(index * 2.399963) * (250 + (index % 5) * 82)}px`,
  rise: `${Math.sin(index * 2.399963) * (190 + (index % 5) * 67)}px`,
  delay: `${(index % 16) * 34}ms`,
  duration: `${1450 + (index % 6) * 95}ms`,
  rotation: `${(index * 73) % 360}deg`,
  color: `var(--confetti-${index % 5 + 1})`,
}));

export function Celebration({ message, impact = false }: { message?: string; impact?: boolean }) {
  return <div className={"celebration-overlay" + (impact ? " celebration-impact" : "")} aria-hidden="true">
    <span className="celebration-glow" />
    {impact && <><span className="celebration-ring celebration-ring-one" /><span className="celebration-ring celebration-ring-two" /><span className="celebration-ring celebration-ring-three" /><span className="celebration-flash" /></>}
    {confetti.map((piece) => <i key={piece.id} className="confetti-piece" style={{
      "--confetti-drift": piece.drift,
      "--confetti-rise": piece.rise,
      "--confetti-delay": piece.delay,
      "--confetti-duration": piece.duration,
      "--confetti-rotation": piece.rotation,
      "--confetti-color": piece.color,
    } as CSSProperties} />)}
    {impact ? <EduCoreLogoArtwork className="celebration-badge-brand" /> : <span className="celebration-badge ms">check</span>}
    {message && <span className="celebration-message"><b>{message}</b><small>مساحتك جاهزة — يلا نبدأ</small></span>}
    <span className="sr-only">تم تسجيل الدخول بنجاح</span>
  </div>;
}
