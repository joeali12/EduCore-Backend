import JSZip from "jszip";

function looksBinary(text: string): boolean {
  if (!text) return true;
  const sample = text.slice(0, 800);
  let bad = 0;
  for (const ch of sample) {
    const c = ch.charCodeAt(0);
    if (c === 0 || c < 9 || (c > 13 && c < 32)) bad += 1;
  }
  return bad > 8 || sample.startsWith("%PDF") || sample.includes("PK\u0003\u0004");
}

async function pdfText(data: ArrayBuffer): Promise<string> {
  const pdfjs = await import("pdfjs-dist");
  const worker = await import("pdfjs-dist/build/pdf.worker.min.mjs?url");
  pdfjs.GlobalWorkerOptions.workerSrc = worker.default;
  const pdf = await pdfjs.getDocument({ data }).promise;
  let text = "";
  for (let i = 1; i <= pdf.numPages; i += 1) {
    const page = await pdf.getPage(i);
    const content = await page.getTextContent();
    text += content.items.map((item) => ("str" in item ? item.str : "")).join(" ") + "\n";
  }
  text = text.replace(/[ \t]+\n/g, "\n").replace(/\n{3,}/g, "\n\n").trim();
  if (text.length < 20) throw new Error("الـ PDF مفيهوش نص مقروء (غالبًا صور). حوّله لنص أو DOCX.");
  return text;
}

async function docxText(data: ArrayBuffer): Promise<string> {
  const zip = await JSZip.loadAsync(data);
  const xml = await zip.file("word/document.xml")?.async("string");
  if (!xml) throw new Error("ملف وورد تالف.");
  const text = xml
    .replace(/<\/w:p>/g, "\n")
    .replace(/<w:tab\/>/g, "\t")
    .replace(/<[^>]+>/g, "")
    .replace(/&amp;/g, "&")
    .replace(/&lt;/g, "<")
    .replace(/&gt;/g, ">")
    .replace(/&quot;/g, '"')
    .replace(/\n{3,}/g, "\n\n")
    .trim();
  if (text.length < 20) throw new Error("ملف الوورد مفيهوش نص كفاية.");
  return text;
}

export async function extractFile(file: File): Promise<string> {
  const name = (file.name || "ملف").toLowerCase();
  const buf = await file.arrayBuffer();
  if (name.endsWith(".txt") || name.endsWith(".md") || name.endsWith(".csv") || (file.type || "").startsWith("text/")) {
    const text = new TextDecoder("utf-8").decode(buf).replace(/\u0000/g, "");
    if (!text.trim() || looksBinary(text)) throw new Error("الملف النصي فاضي أو مش UTF-8.");
    return text;
  }
  if (name.endsWith(".pdf") || file.type === "application/pdf") return pdfText(buf);
  if (name.endsWith(".docx")) return docxText(buf);
  if (name.endsWith(".doc")) throw new Error("صيغة .doc القديمة مش مدعومة. احفظ PDF أو DOCX أو TXT.");
  throw new Error("الصيغة مش مدعومة. ارفع PDF أو DOCX أو TXT.");
}

export type ExtractedSource = { name: string; kind: string; text: string; size: number };

export async function extractFiles(files: File[]): Promise<ExtractedSource[]> {
  const rows: ExtractedSource[] = [];
  for (const file of files) {
    rows.push({
      name: file.name,
      kind: file.name.split(".").pop() || "file",
      text: await extractFile(file),
      size: file.size,
    });
  }
  return rows;
}

export async function extractFileQuiet(file: File): Promise<string> {
  try {
    return (await extractFile(file)).trim();
  } catch {
    return "";
  }
}
