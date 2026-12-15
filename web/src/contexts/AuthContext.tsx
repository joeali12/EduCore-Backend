import { createContext, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import type { Role, User } from "../types";
import { roleLabels } from "../data/navigation";
import { ApiError, authService } from "../services";
import { setActAsTeacherId } from "../services/api-client";
import type { Session } from "../services/api-types";
import { tokenStore } from "../services/token-store";
import { verifyManagedPreviewAccount } from "../services/preview-accounts";

export const useApiAuthentication = import.meta.env.VITE_AUTH_MODE !== "preview";

type AuthContextValue = {
  user: User | null;
  loginPreview: (role: Role) => void;
  loginManagedPreview: (username: string, password: string) => Promise<void>;
  registerPreview: (fullName: string, email: string, role: Role, accountType: string, preferences: string[], tenantName?: string, subject?: string) => void;
  registerApi: (input: {
    fullName: string; email: string; password: string; workspaceName: string; type: string; role: Role; subject?: string;
  }) => Promise<void>;
  loginApi: (email: string, password: string) => Promise<void>;
  activateStudentApi: (username: string, token: string, password: string) => Promise<void>;
  enterTeacherWorkspace: (teacherUserId: string) => Promise<void>;
  exitTeacherWorkspace: () => Promise<void>;
  logout: () => Promise<void>;
  loading: boolean;
  error: string | null;
};

const AuthContext = createContext<AuthContextValue | null>(null);

const demoProfiles: Record<Role, Omit<User, "role" | "roleLabel">> = {
  admin: { id: "demo-owner", name: "أ/ يوسف عبد المنعم", email: "teacher@educore.local", tenantName: "سنتر الفاتح التعليمي" },
  teacher: { id: "demo-teacher", name: "أ/ سامح نصر", email: "chem@educore.local", subject: "كيمياء", tenantName: "سنتر الفاتح الإسلامي" },
  student: { id: "demo-student", name: "يوسف أحمد عبد الرحمن", email: "student@educore.local" },
  secretary: { id: "demo-secretary", name: "أ/ منى ناصر", email: "secretary@educore.local" },
  solo: { id: "demo-solo", name: "أ/ هشام عادل", email: "solo@educore.local", subject: "رياضيات" },
};

export function mapSessionRole(session: Session): Role {
  const backendRole = (session.role || "").toLowerCase();
  const roleMap: Record<string, Role> = {
    owner: "admin",
    admin: "admin",
    none: "admin",
    platformoperator: "admin",
    secretary: "secretary",
    teacher: "teacher",
    student: "student",
    solo: "solo",
    privateteacher: "solo",
  };
  if (roleMap[backendRole]) return roleMap[backendRole];
  if (session.activeTenantId || session.permissions?.length) return "admin";
  return "admin";
}

export function makeUser(session: Session, extras?: Partial<User>): User {
  const role = mapSessionRole(session);
  return {
    id: session.userId,
    name: session.fullName,
    email: session.email,
    role,
    roleLabel: roleLabels[role],
    backendRole: session.role,
    permissions: session.permissions,
    tenantId: session.activeTenantId,
    tenantName: session.activeTenantName,
    realUserId: session.realUserId ?? null,
    actingAsUserId: session.actingAsUserId ?? null,
    actingAsFullName: session.actingAsFullName ?? null,
    ...extras,
  };
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null);
  const [loading, setLoading] = useState(useApiAuthentication && Boolean(tokenStore.getAccess()));
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!useApiAuthentication || !tokenStore.getAccess()) {
      setLoading(false);
      return;
    }
    let active = true;
    authService.session()
      .then((session) => { if (active) setUser(makeUser(session)); })
      .catch((cause: unknown) => {
        if (!active) return;
        if (cause instanceof ApiError && cause.status === 401) {
          tokenStore.clear();
          setUser(null);
          return;
        }
        setError(cause instanceof Error ? cause.message : "تعذر استعادة جلسة الدخول.");
      })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, []);

  useEffect(() => {
    const onExpired = () => {
      setUser(null);
      setError("انتهت جلستك، من فضلك سجّل الدخول مرة أخرى.");
    };
    window.addEventListener("educore:auth-expired", onExpired);
    return () => window.removeEventListener("educore:auth-expired", onExpired);
  }, []);

  const value = useMemo<AuthContextValue>(() => ({
    user,
    loading,
    error,
    loginPreview: (role) => setUser({ ...demoProfiles[role], role, roleLabel: roleLabels[role] }),
    loginManagedPreview: async (username, password) => {
      setError(null);
      const account = await verifyManagedPreviewAccount(username, password);
      if (!account) {
        const message = "اسم المستخدم أو كلمة المرور غير صحيحين، أو الحساب لم يتفعل لسه.";
        setError(message);
        throw new Error(message);
      }
      setUser({
        id: account.id,
        name: account.fullName,
        email: `${account.username}@educore.local`,
        role: account.role,
        roleLabel: roleLabels[account.role],
        backendRole: account.role,
        tenantId: account.ownerId,
        accountType: account.role === "student" ? "center_student" : "center_secretary",
      });
    },
    registerPreview: (fullName, email, role, accountType, preferences, tenantName, subject) => setUser({
      id: `preview-${crypto.randomUUID()}`,
      name: fullName,
      email,
      role,
      roleLabel: roleLabels[role],
      accountType,
      preferences,
      tenantName: tenantName || null,
      ...(role === "teacher" || role === "solo" ? { subject: subject?.trim() || undefined } : {}),
    }),
    registerApi: async ({ fullName, email, password, workspaceName, type, role, subject }) => {
      setError(null);
      try {
        const result = await authService.welcome({ fullName, email, password, workspaceName, type });
        setUser(makeUser(result.session, {
          role,
          roleLabel: roleLabels[role],
          subject,
          tenantName: result.session.activeTenantName || workspaceName,
        }));
      } catch (cause) {
        const message = cause instanceof Error ? cause.message : "تعذر إنشاء المساحة.";
        setError(message);
        throw cause;
      }
    },
    loginApi: async (email, password) => {
      setError(null);
      try {
        const result = await authService.login(email, password);
        setUser(makeUser(result.session));
      } catch (cause) {
        const message = cause instanceof Error ? cause.message : "تعذر تسجيل الدخول.";
        setError(message);
        throw cause;
      }
    },
    activateStudentApi: async (username, token, password) => {
      setError(null);
      setActAsTeacherId(null);
      const result = await authService.activateStudent({ username, token, password });
      setUser(makeUser(result.session));
    },
    enterTeacherWorkspace: async (teacherUserId) => {
      setError(null);
      setActAsTeacherId(teacherUserId);
      try {
        const session = await authService.session();
        setUser(makeUser(session));
      } catch (cause) {
        setActAsTeacherId(null);
        throw cause;
      }
    },
    exitTeacherWorkspace: async () => {
      setError(null);
      setActAsTeacherId(null);
      const session = await authService.session();
      setUser(makeUser(session));
    },
    logout: async () => {
      setError(null);
      setActAsTeacherId(null);
      try { await authService.logout(); }
      finally { setUser(null); }
    },
  }), [user, loading, error]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const context = useContext(AuthContext);
  if (!context) throw new Error("useAuth must be used inside AuthProvider");
  return context;
}
