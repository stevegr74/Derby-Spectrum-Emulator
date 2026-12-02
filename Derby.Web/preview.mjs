import { createReadStream } from "node:fs";
import { stat } from "node:fs/promises";
import { createServer } from "node:http";
import { extname, resolve, sep } from "node:path";
import { fileURLToPath } from "node:url";

const root = resolve(fileURLToPath(new URL("bin/Release/net10.0/publish/wwwroot/", import.meta.url)));
const types = new Map(Object.entries({
    ".html": "text/html; charset=utf-8",
    ".css": "text/css; charset=utf-8",
    ".js": "text/javascript; charset=utf-8",
    ".svg": "image/svg+xml",
    ".json": "application/json",
    ".wasm": "application/wasm"
}));

await stat(resolve(root, "index.html")).catch(() => {
    throw new Error("Run dotnet publish Derby.Web -c Release before starting the preview.");
});

const port = Number(process.env.DERBY_WEB_PORT ?? 8767);
createServer(async (request, response) => {
    try {
        if (request.method !== "GET" && request.method !== "HEAD") {
            response.writeHead(405, { Allow: "GET, HEAD" }).end();
            return;
        }
        const pathname = decodeURIComponent(new URL(request.url, "http://localhost").pathname);
        const path = resolve(root, pathname === "/" ? "index.html" : "." + pathname);
        if (!path.startsWith(root + sep)) {
            response.writeHead(404).end();
            return;
        }
        const info = await stat(path);
        if (!info.isFile()) {
            response.writeHead(404).end();
            return;
        }
        response.writeHead(200, {
            "Content-Type": types.get(extname(path)) ?? "application/octet-stream",
            "Content-Length": info.size,
            "X-Content-Type-Options": "nosniff"
        });
        if (request.method === "HEAD") response.end();
        else createReadStream(path).on("error", () => response.destroy()).pipe(response);
    } catch {
        if (!response.headersSent) response.writeHead(404);
        response.end();
    }
}).listen(port, "127.0.0.1", () => console.log(`DERBY Web Player: http://127.0.0.1:${port}/`));
