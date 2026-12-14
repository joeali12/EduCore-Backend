const logoPath = "/educore-mark.png";

export function EduCoreLogoMark({ className = "" }: { className?: string }) {
  return <span className={"logo-mark " + className} aria-hidden="true">
    <img className="educore-logo-icon" src={logoPath} alt="" />
  </span>;
}

export function EduCoreLogoArtwork({ className = "" }: { className?: string }) {
  return <span className={"educore-logo-artwork " + className} aria-hidden="true">
    <img src={logoPath} alt="" />
  </span>;
}
