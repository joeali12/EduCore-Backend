import { useEffect, useState } from "react";
import { Navigate, Route, Routes, useLocation } from "react-router-dom";
import { useAuth } from "./contexts/AuthContext";
import { AppShell } from "./components/AppShell";
import { LoginPage } from "./pages/LoginPage";
import { WorkspacePage } from "./pages/WorkspacePage";
import { LandingPage } from "./pages/LandingPage";
import { SignupPage } from "./pages/SignupPage";
import { ActivateAccountPage } from "./pages/ActivateAccountPage";
import { AcceptInvitePage } from "./pages/AcceptInvitePage";
import { EduCoreLogoMark } from "./components/EduCoreLogo";

function ProtectedWorkspace() {
  const { user } = useAuth();
  return user ? <AppShell /> : <Navigate to="/login" replace />;
}

function CinematicIntro() {
  const [visible, setVisible] = useState(true);
  useEffect(() => {
    if (!visible) return;
    const duration = window.matchMedia("(prefers-reduced-motion: reduce)").matches ? 1050 : 1550;
    const timer = window.setTimeout(() => setVisible(false), duration);
    return () => window.clearTimeout(timer);
  }, [visible]);
  if (!visible) return null;
  return <div className="cinematic-intro" role="status" aria-label="جاري فتح EduCore">
    <span className="intro-grid" />
    <span className="intro-beam" />
    <div className="intro-lockup">
      <span className="intro-orbit intro-orbit-one" /><span className="intro-orbit intro-orbit-two" />
      <span className="intro-spark intro-spark-one" /><span className="intro-spark intro-spark-two" /><span className="intro-spark intro-spark-three" />
      <EduCoreLogoMark className="intro-logo" />
      <span className="intro-wordmark"><b>EduCore</b><small>التعليم أوضح</small></span>
    </div>
    <span className="intro-caption">بنجهّز مساحتك التعليمية</span>
    <span className="intro-progress"><i /></span>
  </div>;
}

export function App() {
  const { user, loading } = useAuth();
  const location = useLocation();
  if (loading) return <div className="cinematic-intro" role="status" aria-label="جاري استعادة الجلسة"><EduCoreLogoMark className="intro-logo" /><span className="intro-caption">بنجهّز مساحتك التعليمية</span></div>;
  return <>
    <CinematicIntro />
    <div key={location.pathname.startsWith("/app") ? "app" : location.pathname} className="route-transition">
      <Routes>
      <Route path="/" element={user ? <Navigate to="/app/home" replace /> : <LandingPage />} />
      <Route path="/login" element={<LoginPage />} />
      <Route path="/signup" element={<SignupPage />} />
      <Route path="/activate" element={user ? <Navigate to="/app/home" replace /> : <ActivateAccountPage />} />
      <Route path="/accept-invite" element={<AcceptInvitePage />} />
      <Route path="/app" element={<ProtectedWorkspace />}>
        <Route index element={<Navigate to="home" replace />} />
        <Route path="groups/:groupId" element={<WorkspacePage />} />
        <Route path=":page" element={<WorkspacePage />} />
      </Route>
      <Route path="*" element={<Navigate to={user ? "/app/home" : "/login"} replace />} />
      </Routes>
    </div>
  </>;
}
