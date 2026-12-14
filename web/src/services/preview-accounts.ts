import type { Role } from "../types";

export type ManagedPreviewAccount = {
  id: string;
  username: string;
  fullName: string;
  role: "student" | "secretary";
  ownerId: string;
  groupName?: string;
  status: "pending" | "active";
  createdAt: string;
  passwordSalt?: string;
  passwordHash?: string;
};

const storageKey = "educore.preview.managed-accounts.v1";

function readAccounts(): ManagedPreviewAccount[] {
  try {
    const value = localStorage.getItem(storageKey);
    const parsed = value ? JSON.parse(value) as ManagedPreviewAccount[] : [];
    return Array.isArray(parsed) ? parsed : [];
  } catch {
    return [];
  }
}

function writeAccounts(accounts: ManagedPreviewAccount[]) {
  localStorage.setItem(storageKey, JSON.stringify(accounts));
}

export function listManagedPreviewAccounts(ownerId: string, role?: Role): ManagedPreviewAccount[] {
  return readAccounts().filter((account) => account.ownerId === ownerId && (!role || account.role === role));
}

export function createManagedPreviewAccount(input: {
  ownerId: string; fullName: string; role: "student" | "secretary"; groupName?: string; suffix: string;
}): ManagedPreviewAccount {
  const accounts = readAccounts();
  const prefix = input.role === "student" ? "ST" : "SC";
  const initials = staffInitials(input.suffix);
  let username = "";
  do { username = `${prefix}-${randomCode(6)}-${initials}`; }
  while (accounts.some((account) => account.username === username));
  const account: ManagedPreviewAccount = {
    id: crypto.randomUUID(), username, fullName: input.fullName.trim(), role: input.role,
    ownerId: input.ownerId, groupName: input.groupName, status: "pending", createdAt: new Date().toISOString(),
  };
  writeAccounts([account, ...accounts]);
  return account;
}

function randomCode(length: number) {
  const alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
  return Array.from({ length }, () => alphabet[Math.floor(Math.random() * alphabet.length)]).join("");
}

function staffInitials(value: string) {
  const parts = value.trim().split(/\s+/).filter(Boolean);
  const first = latinInitial(parts[0] || "T");
  const last = latinInitial(parts.length > 1 ? parts[parts.length - 1] : "E");
  return `${first}${last}`;
}

function latinInitial(word: string) {
  const map: Record<string, string> = {
    ا: "A", أ: "A", إ: "A", آ: "A", ب: "B", ت: "T", ث: "S", ج: "G", ح: "H", خ: "K",
    د: "D", ذ: "Z", ر: "R", ز: "Z", س: "S", ش: "S", ص: "S", ض: "D", ط: "T", ظ: "Z",
    ع: "A", غ: "G", ف: "F", ق: "Q", ك: "K", ل: "L", م: "M", ن: "N", ه: "H", ة: "H",
    و: "W", ي: "Y", ى: "Y",
  };
  const char = Array.from(word)[0] || "X";
  if (map[char]) return map[char];
  const latin = char.normalize("NFKD").replace(/\p{M}/gu, "");
  return /[a-z]/i.test(latin) ? latin.toUpperCase() : "X";
}

async function hashPassword(password: string, salt: string): Promise<string> {
  const bytes = new TextEncoder().encode(`${salt}:${password}`);
  const digest = await crypto.subtle.digest("SHA-256", bytes);
  return Array.from(new Uint8Array(digest), (value) => value.toString(16).padStart(2, "0")).join("");
}

export async function activateManagedPreviewAccount(username: string, password: string): Promise<boolean> {
  const accounts = readAccounts();
  const accountIndex = accounts.findIndex((account) => account.username.toLowerCase() === username.trim().toLowerCase() && account.status === "pending");
  if (accountIndex < 0) return false;
  const salt = crypto.randomUUID();
  accounts[accountIndex] = {
    ...accounts[accountIndex], status: "active", passwordSalt: salt, passwordHash: await hashPassword(password, salt),
  };
  writeAccounts(accounts);
  return true;
}

export async function verifyManagedPreviewAccount(username: string, password: string): Promise<ManagedPreviewAccount | null> {
  const account = readAccounts().find((item) => item.username.toLowerCase() === username.trim().toLowerCase() && item.status === "active");
  if (!account?.passwordSalt || !account.passwordHash) return null;
  return await hashPassword(password, account.passwordSalt) === account.passwordHash ? account : null;
}

export function managedAccountRoleLabel(role: "student" | "secretary"): string {
  return role === "student" ? "بوابة الطالب" : "الاستقبال";
}

export function activationUrl(username: string): string {
  return `${window.location.origin}/activate?username=${encodeURIComponent(username)}`;
}
