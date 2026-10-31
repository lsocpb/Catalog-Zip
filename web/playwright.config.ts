import { defineConfig } from "@playwright/test";
export default defineConfig({
    testDir: "./tests",
    outputDir: "../.artifacts/m5/playwright",
    reporter: [
        ["list"],
        ["html", { outputFolder: "../.artifacts/m5/report", open: "never" }],
    ],
    timeout: 30000,
    expect: { timeout: 10000 },
    fullyParallel: false,
    workers: 1,
    use: {
        baseURL: "https://localhost:7241",
        browserName: "chromium",
        trace: "retain-on-failure",
        screenshot: "only-on-failure",
    },
    projects: [
        { name: "ui", testMatch: "**/*.ui.spec.ts" },
        { name: "backend", testMatch: "**/*.backend.spec.ts" },
        { name: "visual", testMatch: "**/*.visual.spec.ts" },
    ],
    webServer: {
        command:
            "dotnet run --project ../tests/e2e/Framepack.BrowserHost.csproj --no-restore --no-launch-profile",
        url: "https://localhost:7241",
        reuseExistingServer: !process.env.CI,
        timeout: 60000,
    },
});
