import { chmodSync, copyFileSync, existsSync, mkdirSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const dest = join(root, "public", "downloads");
mkdirSync(dest, { recursive: true });

const release = join(root, "src-tauri", "target", "release");
const bundle = join(release, "bundle");
const map = [
  [join(bundle, "nsis/EduCore_0.1.0_x64-setup.exe"), "EduCore-VOLTIQ-Windows-Setup.exe"],
  [join(bundle, "appimage/EduCore_0.1.0_amd64.AppImage"), "EduCore-VOLTIQ.AppImage"],
  [join(bundle, "deb/EduCore_0.1.0_amd64.deb"), "EduCore-VOLTIQ.deb"],
  [join(bundle, "dmg/EduCore_0.1.0_aarch64.dmg"), "EduCore-VOLTIQ.dmg"],
  [join(bundle, "dmg/EduCore_0.1.0_x64.dmg"), "EduCore-VOLTIQ.dmg"],
  [join(release, "educore"), "EduCore-VOLTIQ-linux"],
  [join(release, "educore.exe"), "EduCore-VOLTIQ-Windows.exe"],
];

let copied = 0;
for (const [source, to] of map) {
  if (!existsSync(source)) continue;
  const target = join(dest, to);
  copyFileSync(source, target);
  try { chmodSync(target, 0o755); } catch { /* windows */ }
  copied += 1;
  console.log("copied", to);
}

if (!copied) {
  console.error("No desktop binary found. From the repo root:");
  console.error("  cd /home/youssef/code/EduCore-DEMO-1/web && npm run desktop:build");
  process.exit(1);
}
