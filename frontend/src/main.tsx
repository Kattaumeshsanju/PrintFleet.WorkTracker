import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { BrowserRouter } from "react-router-dom";
import App from "./App.tsx";
import { AppErrorBoundary } from "./components/AppErrorBoundary.tsx";
import { AuthProvider } from "./auth/AuthContext.tsx";
import { ToastProvider } from "./components/ui.tsx";
import { serverUnderMaintenance } from "./maintenance.ts";
import { MaintenancePage } from "./pages/MaintenancePage.tsx";
import { watchForUpdates } from "./reloadOnUpdate.ts";
import "./index.css";

watchForUpdates();

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    {serverUnderMaintenance ? <MaintenancePage /> : (
      <AppErrorBoundary>
        <BrowserRouter>
          <ToastProvider>
            <AuthProvider>
              <App />
            </AuthProvider>
          </ToastProvider>
        </BrowserRouter>
      </AppErrorBoundary>
    )}
  </StrictMode>,
);
