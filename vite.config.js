import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// https://vitejs.dev/config/
export default defineConfig({
  clearScreen: false,
  plugins: [react()],
  server: {
    watch: {
      ignored: ["**/*.fs"], // F# 文件由 fable watch 负责
    },
    port: 5173,
    open: true,
  },
});
