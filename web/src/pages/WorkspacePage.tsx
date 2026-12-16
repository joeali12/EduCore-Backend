import { Navigate } from "react-router-dom";

export function WorkspacePage() {
  // AppShell renders active and parallel tabs persistently via WorkspaceTabsProvider.
  return null;
}

export function LegacyAiRedirect() {
  return <Navigate to="/app/home" replace />;
}
