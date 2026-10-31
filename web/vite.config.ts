import { defineConfig } from "vite";
import { readFileSync } from "node:fs";
import { resolve } from "node:path";

export default defineConfig(({ command }) => ({
    server:
        command === "serve"
            ? {
                  port: 5173,
                  strictPort: true,
                  https: {
                      cert: readFileSync(
                          resolve("../.local/https/localhost.pem"),
                      ),
                      key: readFileSync(
                          resolve("../.local/https/localhost.key"),
                      ),
                  },
                  proxy: {
                      "/api": {
                          target: "https://localhost:7240",
                          // Preserve browser Origin and Host; backend Origin must be https://localhost:5173.
                          changeOrigin: false,
                          secure: true,
                      },
                  },
              }
            : undefined,
}));
