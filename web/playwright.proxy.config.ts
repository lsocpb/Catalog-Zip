import { defineConfig } from "@playwright/test";
export default defineConfig({
    testDir: "./tests",
    testMatch: "**/*.proxy.spec.ts",
    outputDir: "../.artifacts/m5/proxy",
    reporter: "list",
    use: { baseURL: "https://localhost:5173", browserName: "chromium" },
    webServer: [
        {
            command:
                "dotnet run --project ../src/CatalogZip.Api --no-build --no-restore --no-launch-profile -- --urls https://localhost:7240",
            url: "https://localhost:7240/api/session",
            reuseExistingServer: !process.env.CI,
            env: {
                CatalogZip__Origin: "https://localhost:5173",
                CatalogZip__DataRoot: "../../.local/m5-proxy",
            },
        },
        {
            command: "npm run dev",
            url: "https://localhost:5173",
            reuseExistingServer: !process.env.CI,
        },
    ],
});
