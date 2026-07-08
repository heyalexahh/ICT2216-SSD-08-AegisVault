// ZAP HTTP Sender script — authenticated-DAST header injector.
//
// Runs inside ZAP's networking layer, so it stamps the captured session cookie + the
// double-submit CSRF header onto EVERY outgoing request: spider, requestor and active
// scanner alike. This is the guaranteed-add mechanism that the `replacer` job only does
// unreliably (replacer add-vs-replace behaviour varies by build).
//
// Creds are read once from /zap/wrk/auth.env, which authenticate.mjs writes before ZAP
// starts:  AEGIS_SESSION=... / AEGIS_CSRF=...   (so there is no placeholder substitution
// to get wrong — the same file the login driver produced is the file this script consumes).

var SESSION = null;
var CSRF = null;
var loaded = false;

function ensureCreds() {
  if (loaded) return;
  loaded = true;
  try {
    var Files = Java.type("java.nio.file.Files");
    var Paths = Java.type("java.nio.file.Paths");
    var lines = Files.readAllLines(Paths.get("/zap/wrk/auth.env"));
    for (var i = 0; i < lines.size(); i++) {
      var line = ("" + lines.get(i)).trim();
      var eq = line.indexOf("=");
      if (eq < 0) continue;
      var key = line.substring(0, eq).trim();
      var val = line.substring(eq + 1).trim();
      if (key === "AEGIS_SESSION") SESSION = val;
      else if (key === "AEGIS_CSRF") CSRF = val;
    }
    print("auth-injector: loaded creds (session=" + (SESSION ? "yes" : "MISSING") +
          ", csrf=" + (CSRF ? "yes" : "MISSING") + ")");
  } catch (e) {
    print("auth-injector: FAILED to read /zap/wrk/auth.env: " + e);
  }
}

// Called for every request ZAP is about to send.
function sendingRequest(msg, initiator, helper) {
  ensureCreds();
  if (!SESSION || !CSRF) return;
  var headers = msg.getRequestHeader();
  headers.setHeader("Cookie", "aegis_session=" + SESSION + "; aegis_csrf=" + CSRF);
  headers.setHeader("X-CSRF-Token", CSRF);
}

// Called for every response — nothing to do.
function responseReceived(msg, initiator, helper) {}
