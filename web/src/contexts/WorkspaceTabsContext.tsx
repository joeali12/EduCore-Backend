import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import { navigation } from "../data/navigation";
import { useAuth } from "./AuthContext";

export type WorkspaceTab = {
  id: string;
  page: string;
  groupId?: string;
  title: string;
  icon: string;
  instanceNum: number;
};

type TabsState = {
  tabs: WorkspaceTab[];
  activeTabId: string;
};

type OpenTabOptions = {
  groupId?: string;
  title?: string;
  icon?: string;
  forceNew?: boolean;
  syncUrl?: boolean;
};

type WorkspaceTabsContextValue = {
  tabs: WorkspaceTab[];
  activeTabId: string;
  examsGroupHint: string | null;
  openOrFocusTab: (page: string, opts?: OpenTabOptions) => void;
  activateTab: (tabId: string) => void;
  closeTab: (tabId: string) => void;
  openGroupTab: (group: { id: string; name: string }, opts?: { forceNew?: boolean }) => void;
  openExamsForGroup: (groupId: string) => void;
};

const WorkspaceTabsContext = createContext<WorkspaceTabsContextValue | null>(null);

function makeInitialTab(role: keyof typeof navigation): WorkspaceTab {
  const homeItem = navigation[role][0] || { id: "home", label: "الرئيسية", icon: "dashboard" };
  return {
    id: `tab-home-${crypto.randomUUID().slice(0, 8)}`,
    page: homeItem.id,
    title: homeItem.label,
    icon: homeItem.icon,
    instanceNum: 1,
  };
}

function makeInitialState(role: keyof typeof navigation): TabsState {
  const initial = makeInitialTab(role);
  return { tabs: [initial], activeTabId: initial.id };
}

function routePathFor(page: string, groupId?: string) {
  if (page === "group-detail" && groupId) return `/app/groups/${groupId}`;
  return `/app/${page}`;
}

export function WorkspaceTabsProvider({ children }: { children: ReactNode }) {
  const { user } = useAuth();
  const location = useLocation();
  const navigate = useNavigate();
  const role = user?.role ?? "admin";
  const identityKey = `${user?.id || "anon"}:${role}:${user?.actingAsUserId || "self"}`;

  const [state, setState] = useState<TabsState>(() => makeInitialState(role));
  const [examsGroupHint, setExamsGroupHint] = useState<string | null>(null);
  const skipUrlSyncRef = useRef(false);
  const prevIdentityRef = useRef(identityKey);

  useEffect(() => {
    if (prevIdentityRef.current !== identityKey) {
      prevIdentityRef.current = identityKey;
      setState(makeInitialState(role));
      setExamsGroupHint(null);
    }
  }, [identityKey, role]);

  const metaFor = useCallback((page: string, customTitle?: string, customIcon?: string) => {
    if (page === "group-detail") {
      return { title: customTitle || "تفاصيل المجموعة", icon: customIcon || "groups" };
    }
    const found = navigation[role].find((item) => item.id === page);
    return {
      title: customTitle || found?.label || "مساحة العمل",
      icon: customIcon || found?.icon || "tab",
    };
  }, [role]);

  const openOrFocusTab = useCallback((page: string, opts?: OpenTabOptions) => {
    const allowed = page === "group-detail" || navigation[role].some((item) => item.id === page);
    const targetPage = allowed ? page : "home";
    const targetGroupId = targetPage === "group-detail" ? opts?.groupId : undefined;

    setState((current) => {
      if (!opts?.forceNew) {
        const existing = current.tabs.find((t) => t.page === targetPage && (t.groupId || undefined) === targetGroupId);
        if (existing) {
          if (current.activeTabId === existing.id) return current;
          return { ...current, activeTabId: existing.id };
        }
      }

      const sameCount = current.tabs.filter((t) => t.page === targetPage && (t.groupId || undefined) === targetGroupId).length;
      const instanceNum = sameCount + 1;
      const meta = metaFor(targetPage, opts?.title, opts?.icon);
      const created: WorkspaceTab = {
        id: `tab-${targetPage}-${crypto.randomUUID().slice(0, 8)}`,
        page: targetPage,
        groupId: targetGroupId,
        title: meta.title,
        icon: meta.icon,
        instanceNum,
      };
      return {
        tabs: [...current.tabs, created],
        activeTabId: created.id,
      };
    });

    if (opts?.syncUrl !== false) {
      const nextPath = routePathFor(targetPage, targetGroupId);
      if (location.pathname !== nextPath) {
        skipUrlSyncRef.current = true;
        navigate(nextPath);
      }
    }
  }, [location.pathname, metaFor, navigate, role]);

  const activateTab = useCallback((tabId: string) => {
    const target = state.tabs.find((t) => t.id === tabId);
    if (!target) return;
    setState((current) => ({ ...current, activeTabId: tabId }));
    const nextPath = routePathFor(target.page, target.groupId);
    if (location.pathname !== nextPath) {
      skipUrlSyncRef.current = true;
      navigate(nextPath);
    }
  }, [location.pathname, navigate, state.tabs]);

  const closeTab = useCallback((tabId: string) => {
    const current = state.tabs;
    if (current.length <= 1) {
      const fresh = makeInitialState(role);
      setState(fresh);
      const nextPath = routePathFor(fresh.tabs[0].page, fresh.tabs[0].groupId);
      if (location.pathname !== nextPath) {
        skipUrlSyncRef.current = true;
        navigate(nextPath);
      }
      return;
    }

    const idx = current.findIndex((t) => t.id === tabId);
    if (idx === -1) return;
    const nextList = current.filter((t) => t.id !== tabId);
    let nextActiveId = state.activeTabId;
    if (state.activeTabId === tabId) {
      const fallback = nextList[Math.max(0, idx - 1)] || nextList[0];
      nextActiveId = fallback.id;
      const nextPath = routePathFor(fallback.page, fallback.groupId);
      if (location.pathname !== nextPath) {
        skipUrlSyncRef.current = true;
        navigate(nextPath);
      }
    }
    setState({ tabs: nextList, activeTabId: nextActiveId });
  }, [location.pathname, navigate, role, state.activeTabId, state.tabs]);

  const openGroupTab = useCallback((group: { id: string; name: string }, opts?: { forceNew?: boolean }) => {
    openOrFocusTab("group-detail", {
      groupId: group.id,
      title: group.name,
      icon: "groups",
      forceNew: opts?.forceNew,
    });
  }, [openOrFocusTab]);

  const openExamsForGroup = useCallback((groupId: string) => {
    setExamsGroupHint(groupId);
    openOrFocusTab("exams");
  }, [openOrFocusTab]);

  useEffect(() => {
    if (skipUrlSyncRef.current) {
      skipUrlSyncRef.current = false;
      return;
    }
    if (!location.pathname.startsWith("/app")) return;
    const groupMatch = location.pathname.match(/^\/app\/groups\/([^/]+)$/);
    if (groupMatch?.[1]) {
      openOrFocusTab("group-detail", { groupId: groupMatch[1], syncUrl: false });
      return;
    }
    const pageSegment = location.pathname.replace(/^\/app\/?/, "").split("/")[0] || "home";
    if (pageSegment === "ai") {
      skipUrlSyncRef.current = true;
      navigate("/app/home", { replace: true });
      openOrFocusTab("home", { syncUrl: false });
      return;
    }
    openOrFocusTab(pageSegment, { syncUrl: false });
  }, [location.pathname, navigate, openOrFocusTab]);

  const value = useMemo<WorkspaceTabsContextValue>(() => ({
    tabs: state.tabs,
    activeTabId: state.activeTabId,
    examsGroupHint,
    openOrFocusTab,
    activateTab,
    closeTab,
    openGroupTab,
    openExamsForGroup,
  }), [state.tabs, state.activeTabId, examsGroupHint, openOrFocusTab, activateTab, closeTab, openGroupTab, openExamsForGroup]);

  return <WorkspaceTabsContext.Provider value={value}>{children}</WorkspaceTabsContext.Provider>;
}

export function useWorkspaceTabs() {
  const ctx = useContext(WorkspaceTabsContext);
  if (!ctx) throw new Error("useWorkspaceTabs must be used inside WorkspaceTabsProvider");
  return ctx;
}

export function useWorkspaceTabsOptional() {
  return useContext(WorkspaceTabsContext);
}
