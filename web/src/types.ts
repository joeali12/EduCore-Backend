export type Role = "admin" | "teacher" | "student" | "secretary" | "solo";

export type User = {
  id: string;
  name: string;
  email: string;
  role: Role;
  roleLabel: string;
  subject?: string;
  backendRole?: string;
  permissions?: string[];
  tenantId?: string | null;
  tenantName?: string | null;
  realUserId?: string | null;
  actingAsUserId?: string | null;
  actingAsFullName?: string | null;
  accountType?: string;
  preferences?: string[];
};

export type NavItem = {
  id: string;
  label: string;
  icon: string;
};

export type Student = {
  id: string;
  name: string;
  group: string;
  status: "مستحق" | "مسدد" | "متأخر";
};
