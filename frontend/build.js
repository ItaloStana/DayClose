const fs = require("fs");
const api = process.env.DAYCLOSE_API_URL || "https://dayclose.onrender.com";
fs.writeFileSync(
  "config.js",
  `window.DAYCLOSE_API=${JSON.stringify(api.replace(/\/$/, ""))};\n`,
  "utf8"
);
console.log("config.js →", api);