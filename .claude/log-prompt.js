// Appends every prompt submitted in this project to .claude/prompts.log, with the time.
// Wired up as a UserPromptSubmit hook in .claude/settings.local.json; receives the hook
// payload as JSON on stdin and prints nothing, so it stays invisible during a session.
const fs = require("fs");
const path = require("path");

const logFile = path.join(__dirname, "prompts.log");

let raw = "";
process.stdin.setEncoding("utf8");
process.stdin.on("data", chunk => (raw += chunk));
process.stdin.on("end", () => {
  let prompt = "";
  try {
    prompt = JSON.parse(raw).prompt ?? "";
  } catch {
    prompt = raw.trim();   // not the payload we expect — keep the text rather than lose it
  }
  if (!prompt) return;

  // "2026-10-19 14:23:45": local time, and sorts the same way it reads.
  const stamp = new Date().toLocaleString("sv-SE");
  fs.appendFileSync(logFile, `===== ${stamp} =====\n${prompt}\n\n`, "utf8");
});
