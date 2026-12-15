import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { navigation } from "../data/navigation";
import { useAuth } from "../contexts/AuthContext";
import { WorkspaceTabsProvider, useWorkspaceTabs, type WorkspaceTab } from "../contexts/WorkspaceTabsContext";
import { EduCoreLogoMark } from "./EduCoreLogo";
import { FloatingVoltIqWidget } from "./FloatingVoltIqWidget";
import { DashboardPage } from "../pages/DashboardPage";
import { RoleWorkspacePage } from "../pages/RoleWorkspacePage";
import { ManagedAccountsPage } from "../pages/ManagedAccountsPage";
import { TeamManagementPage } from "../pages/TeamManagementPage";
import { GroupDetailPage } from "../pages/GroupDetailPage";
import { ExamsPage } from "../pages/ExamsPage";

const LogoMark = () => <EduCoreLogoMark />;

function TabPaneContent({ tab }: { tab: WorkspaceTab }) {
  const { user } = useAuth();
  if (!user) return null;

  if (tab.page === "home") return <DashboardPage />;
  if (tab.page === "group-detail" && tab.groupId) {
    return <GroupDetailPage groupId={tab.groupId} role={user.role} subject={user.subject} />;
  }
  if (tab.page === "exams") {
    return <ExamsPage role={user.role} subject={user.subject} />;
  }
  if (tab.page === "students") {
    return <RoleWorkspacePage role={user.role} page="students" subject={user.subject} />;
  }
  const previewAccounts = import.meta.env.VITE_PREVIEW_ACCOUNTS === "true";
  if (tab.page === "staff" && previewAccounts && (user.role === "teacher" || user.role === "admin")) {
    return <ManagedAccountsPage ownerId={user.id} accountRole="secretary" />;
  }
  if (tab.page === "teachers" || tab.page === "staff") {
    return <TeamManagementPage mode={tab.page} />;
  }
  return <RoleWorkspacePage role={user.role} page={tab.page} subject={user.subject} />;
}

function ShellContent() {
  const { user, logout, exitTeacherWorkspace } = useAuth();
  const { tabs, activeTabId, openOrFocusTab, activateTab, closeTab } = useWorkspaceTabs();
  const navigate = useNavigate();
  const [newMenuOpen, setNewMenuOpen] = useState(false);
  const [paletteOpen, setPaletteOpen] = useState(false);
  const [paletteQuery, setPaletteQuery] = useState("");

  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
        e.preventDefault();
        setPaletteOpen((v) => !v);
        setPaletteQuery("");
      } else if (e.key === "Escape") {
        setPaletteOpen(false);
      }
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, []);

  if (!user) return null;

  const items = navigation[user.role];
  const spaceName = user.role === "solo"
    ? user.subject ? `مدرس مستقل · ${user.subject}` : "مدرس مستقل"
    : user.name;
  const activeTab = tabs.find((t) => t.id === activeTabId) || tabs[0];

  const leaveTeacherWorkspace = async () => {
    await exitTeacherWorkspace();
    openOrFocusTab("teachers");
  };

  return (
    <div className="app-shell">
      <aside className="sidebar">
        <div className="brand"><LogoMark /><div><b>EduCore</b><span>{spaceName}</span></div></div>
        <div className="role-pill">{user.roleLabel}</div>
        <nav className="side-nav" aria-label="القائمة الرئيسية">
          {items.map((item) => {
            const isActive = activeTab?.page === item.id;
            return (
              <div className="side-nav-row" key={item.id}>
                <button
                  type="button"
                  className={"nav-link" + (isActive ? " active" : "")}
                  onClick={() => {
                    openOrFocusTab(item.id);
                    document.querySelector(".sidebar")?.classList.remove("open");
                  }}
                >
                  <span className="ms" aria-hidden="true">{item.icon}</span>
                  <span>{item.label}</span>
                </button>
                <button
                  type="button"
                  className="side-new-tab-btn"
                  title={`فتح "${item.label}" في تاب جديد`}
                  aria-label={`فتح "${item.label}" في تاب جديد`}
                  onClick={(e) => {
                    e.stopPropagation();
                    openOrFocusTab(item.id, { forceNew: true });
                    document.querySelector(".sidebar")?.classList.remove("open");
                  }}
                >
                  <span className="ms" aria-hidden="true">add</span>
                </button>
              </div>
            );
          })}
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
        {user.actingAsUserId && (
          <div className="act-as-bar" role="status">
            <div className="act-as-copy">
              <span className="ms" aria-hidden="true">visibility</span>
              <span>أنت تتصفح الآن مساحة المدرس: <b>{user.actingAsFullName || user.name}</b></span>
            </div>
            <button type="button" className="button white compact" onClick={() => { void leaveTeacherWorkspace(); }}>
              العودة لإدارة السنتر
            </button>
          </div>
        )}

        <div className="workspace-tabs-bar" role="tablist" aria-label="التابات المفتوحة">
          <div className="workspace-tabs-scroll">
            {tabs.map((tab) => {
              const selected = tab.id === activeTabId;
              const label = tab.instanceNum > 1 ? `${tab.title} (${tab.instanceNum})` : tab.title;
              return (
                <div
                  key={tab.id}
                  role="tab"
                  aria-selected={selected}
                  className={"workspace-tab" + (selected ? " active" : "")}
                >
                  <button type="button" className="workspace-tab-btn" onClick={() => activateTab(tab.id)}>
                    <span className="ms" aria-hidden="true">{tab.icon}</span>
                    <span>{label}</span>
                  </button>
                  {tabs.length > 1 && (
                    <button
                      type="button"
                      className="workspace-tab-close"
                      aria-label={`إغلاق ${label}`}
                      onClick={(e) => {
                        e.stopPropagation();
                        closeTab(tab.id);
                      }}
                    >
                      <span className="ms" aria-hidden="true">close</span>
                    </button>
                  )}
                </div>
              );
            })}
          </div>

          <div className="tab-new-anchor">
            <button
              type="button"
              className="tab-new-btn"
              title="بحث سريع في الصفحات (Ctrl+K)"
              style={{ marginInlineEnd: "6px" }}
              onClick={() => { setPaletteOpen(true); setPaletteQuery(""); }}
            >
              <span className="ms" aria-hidden="true">search</span>
              <kbd className="cmd-kbd" dir="ltr">Ctrl+K</kbd>
            </button>
            <button
              type="button"
              className="tab-new-btn"
              title="فتح تاب موازي جديد"
              onClick={() => setNewMenuOpen((v) => !v)}
            >
              <span className="ms" aria-hidden="true">add</span>
              <span>تاب جديد</span>
            </button>
            {newMenuOpen && (
              <div className="tab-new-menu" role="menu">
                <div className="tab-new-menu-head">اختر صفحة لفتحها في تاب موازي:</div>
                {items.map((item) => (
                  <button
                    key={item.id}
                    type="button"
                    role="menuitem"
                    className="tab-new-menu-item"
                    onClick={() => {
                      openOrFocusTab(item.id, { forceNew: true });
                      setNewMenuOpen(false);
                    }}
                  >
                    <span className="ms" aria-hidden="true">{item.icon}</span>
                    <span>{item.label}</span>
                  </button>
                ))}
              </div>
            )}
          </div>
        </div>

        <button className="icon-button mobile-menu" aria-label="فتح القائمة" onClick={() => document.querySelector(".sidebar")?.classList.toggle("open")}>
          <span className="ms" aria-hidden="true">menu</span>
        </button>

        <main className="page-content">
          {tabs.map((tab) => (
            <div
              key={tab.id}
              className="workspace-tab-pane"
              style={{ display: tab.id === activeTabId ? "block" : "none" }}
              aria-hidden={tab.id !== activeTabId}
            >
              <TabPaneContent tab={tab} />
            </div>
          ))}
        </main>
      </div>

      {/* Floating Volt IQ interactive assistant: admin, solo, and student ONLY */}
      <FloatingVoltIqWidget role={user.role} userId={user.id} />

      {paletteOpen && (() => {
        const q = paletteQuery.trim().toLowerCase();
        const filtered = items.filter((it) => !q || it.label.toLowerCase().includes(q) || it.id.toLowerCase().includes(q));
        const canVoltIq = user.role === "admin" || user.role === "solo" || user.role === "student";
        return (
          <div className="modal-backdrop" role="dialog" aria-modal="true" onClick={() => setPaletteOpen(false)}>
            <div className="modal-card cmd-palette" onClick={(e) => e.stopPropagation()}>
              <div className="cmd-input-row">
                <span className="ms" aria-hidden="true">search</span>
                <input
                  autoFocus
                  className="input"
                  placeholder="انتقل لأي صفحة فوراً… (اكتب الاسم)"
                  value={paletteQuery}
                  onChange={(e) => setPaletteQuery(e.target.value)}
                />
                <kbd className="cmd-kbd">ESC</kbd>
              </div>
              <div className="cmd-list">
                {canVoltIq && (
                  <button
                    type="button"
                    className="cmd-item"
                    onClick={() => { setPaletteOpen(false); window.dispatchEvent(new Event("voltiq:open")); }}
                  >
                    <span className="ms" aria-hidden="true">auto_awesome</span>
                    <span>فتح المساعد الذكي Volt IQ</span>
                    <small className="muted">عائم</small>
                  </button>
                )}
                {filtered.map((item) => (
                  <button
                    key={item.id}
                    type="button"
                    className="cmd-item"
                    onClick={() => { openOrFocusTab(item.id); setPaletteOpen(false); }}
                  >
                    <span className="ms" aria-hidden="true">{item.icon}</span>
                    <span>{item.label}</span>
                    <small className="muted">فتح</small>
                  </button>
                ))}
                {filtered.length === 0 && <div className="muted" style={{ padding: "12px", textAlign: "center" }}>مفيش نتائج مطابقة.</div>}
              </div>
            </div>
          </div>
        );
      })()}
    </div>
  );
}

export function AppShell() {
  return (
    <WorkspaceTabsProvider>
      <ShellContent />
    </WorkspaceTabsProvider>
  );
}
