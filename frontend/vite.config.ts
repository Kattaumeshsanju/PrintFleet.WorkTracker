import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";

// WT_WEB_PORT and WT_API_URL let a second copy run beside the live site
// (for example a test copy on port 5184 talking to an API on 5090).
const webPort = Number(process.env.WT_WEB_PORT ?? 5174);
const apiUrl = process.env.WT_API_URL ?? "http://127.0.0.1:5080";

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    host: true,
    port: webPort,
    strictPort: true,
    allowedHosts: true,
    proxy: { "/api": { target: apiUrl, changeOrigin: true } },
  },
});
