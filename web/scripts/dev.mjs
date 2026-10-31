import { spawnSync } from "node:child_process";
import process from "node:process";
import { resolve } from "node:path";
const result = spawnSync(
    process.execPath,
    [
        "node_modules/vite/bin/vite.js",
        "--host",
        "localhost",
        ...process.argv.slice(2),
    ],
    {
        stdio: "inherit",
        env: {
            ...process.env,
            NODE_EXTRA_CA_CERTS: resolve("../.local/https/localhost.pem"),
        },
    },
);
process.exit(result.status ?? 1);
