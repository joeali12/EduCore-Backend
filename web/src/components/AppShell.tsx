import { NavLink, Outlet, useNavigate } from "react-router-dom";
import { navigation } from "../data/navigation";
import { useAuth } from "../contexts/AuthContext";
import { EduCoreLogoMark } from "./EduCoreLogo";

const LogoMark = () => <EduCoreLogoMark />;

export function AppShell() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  if (!user) return null;
  const items = navigation[user.role];
  const spaceName = user.role === "solo"
    ? user.subject ? `مدرس مستقل · ${user.subject}` : "مدرس مستقل"
    : user.name;

  return (
    <div className="app-shell">
      <aside className="sidebar">
        <div className="brand"><LogoMark /><div><b>EduCore</b><span>{spaceName}</span></div></div>
        <div className="role-pill">{user.roleLabel}</div>
        <nav className="side-nav" aria-label="القائمة الرئيسية">
          {items.map((item) => (
            <NavLink key={item.id} to={"/app/" + item.id} className={({ isActive }) => "nav-link" + (isActive ? " active" : "")}>
              <span className="ms" aria-hidden="true">{item.icon}</span><span>{item.label}</span>
            </NavLink>
          ))}
        </nav>
        <div className="sidebar-footer">
          <div className="avatar">{user.name.slice(0, 1)}</div>
          <div className="profile-copy"><b>{user.name}</b><span>{user.roleLabel}</span></div>
          <button className="icon-button inverse" aria-label="تسجيل الخروج" title="تسجيل الخروج" onClick={() => { logout(); navigate("/login"); }}>
            <span className="ms" aria-hidden="true">logout</span>
          </button>
        </div>
      </aside>
      <div className="workspace">
        <button className="icon-button mobile-menu" aria-label="فتح القائمة" onClick={() => document.querySelector(".sidebar")?.classList.toggle("open")}>
          <span className="ms" aria-hidden="true">menu</span>
        </button>
        <main className="page-content"><Outlet /></main>
      </div>
    </div>
  );
}
