const ALIASES: Record<string, string[]> = {
  محمد: ["mohamed", "mohammed", "muhammad", "mhmd"],
  mohamed: ["محمد", "محمود", "mohammed"],
  mohammed: ["محمد", "mohamed"],
  محمود: ["mahmoud", "mohamed"],
  mahmoud: ["محمود"],
  احمد: ["ahmed", "ahmad"],
  ahmed: ["احمد", "أحمد"],
  علي: ["ali"],
  ali: ["علي", "على"],
  عمر: ["omar"],
  omar: ["عمر"],
  يوسف: ["youssef", "yousef", "yusuf"],
  youssef: ["يوسف"],
};

export function foldArabicLatin(value: string) {
  return value
    .normalize("NFKD")
    .replace(/\p{M}/gu, "")
    .replace(/[أإآٱ]/g, "ا")
    .replace(/ى/g, "ي")
    .replace(/ة/g, "ه")
    .replace(/[^\p{L}\p{N}\s-]/gu, " ")
    .replace(/\s+/g, " ")
    .trim()
    .toLowerCase();
}

function levenshtein(a: string, b: string) {
  if (a === b) return 0;
  const rows = a.length + 1;
  const cols = b.length + 1;
  const grid = Array.from({ length: rows }, () => new Array<number>(cols).fill(0));
  for (let i = 0; i < rows; i += 1) grid[i][0] = i;
  for (let j = 0; j < cols; j += 1) grid[0][j] = j;
  for (let i = 1; i < rows; i += 1) {
    for (let j = 1; j < cols; j += 1) {
      const cost = a[i - 1] === b[j - 1] ? 0 : 1;
      grid[i][j] = Math.min(grid[i - 1][j] + 1, grid[i][j - 1] + 1, grid[i - 1][j - 1] + cost);
    }
  }
  return grid[a.length][b.length];
}

export function fuzzyMatch(query: string, ...haystacks: Array<string | null | undefined>) {
  const q = foldArabicLatin(query);
  if (!q) return true;
  const blob = foldArabicLatin(haystacks.filter(Boolean).join(" "));
  if (blob.includes(q)) return true;
  const tokens = blob.split(" ");
  if (tokens.some((token) => token.startsWith(q) || q.startsWith(token))) return true;
  const extras = ALIASES[q] || [];
  if (extras.some((alias) => blob.includes(foldArabicLatin(alias)))) return true;
  if (q.length >= 3) {
    const limit = q.length <= 5 ? 1 : 2;
    if (tokens.some((token) => token.length >= 3 && levenshtein(q, token) <= limit)) return true;
  }
  return false;
}

export function qrImageUrl(payload: string, size = 140) {
  return `https://api.qrserver.com/v1/create-qr-code/?size=${size}x${size}&data=${encodeURIComponent(payload)}`;
}
