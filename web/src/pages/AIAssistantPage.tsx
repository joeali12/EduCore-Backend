import { Navigate } from "react-router-dom";

// Volt IQ interactive chat moved into FloatingVoltIqWidget; exam design moved to /app/exams.
export function AIAssistantPage() {
  return <Navigate to="/app/home" replace />;
}
