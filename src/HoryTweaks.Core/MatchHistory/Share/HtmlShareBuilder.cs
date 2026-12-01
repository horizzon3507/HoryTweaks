using System.Text.Encodings.Web;
using System.Text.Json;

namespace HoryTweaks.Core.MatchHistory.Share;

/// <summary>
/// Builds a single self-contained HTML page that replays a recorded match in any browser, with no
/// install and no external resources — every byte of data, style and logic is inline, because the
/// page must work when opened from a chat app on a phone with no game and no server to fall back to.
/// Privacy filtering is applied before anything is embedded, so a name that is hidden never reaches
/// the page at all — there is no "unhide" path in the viewer, by design.
/// </summary>
internal static class HtmlShareBuilder
{
    /// <summary>
    /// The official player colors, in <c>ColorId</c> order (Red … Coral), as decompiled from the
    /// game's <c>Palette.PlayerColors</c>. Hardcoded because the page renders without the game;
    /// ids outside the table — modded colors — fall back to a neutral gray rather than black,
    /// which would read as the Black crewmate.
    /// </summary>
    private static readonly string[] ColorHex =
    [
        "#C61111", "#132ED2", "#11802D", "#EE54BB", "#F07D0D", "#F6F657",
        "#3F474E", "#D7E1F1", "#6B2FBC", "#71491E", "#38FFDD", "#50F039",
        "#5F1D2E", "#ECC0D3", "#F0E7A8", "#758593", "#918877", "#D76464"
    ];

    private const string FallbackColor = "#8E9AAF";

    /// <summary>
    /// Map display names by <see cref="MatchRecord.MapId"/>. Unknown ids — modded maps — degrade
    /// to a numbered label, since the geometry is still replayable even when the map is not named.
    /// </summary>
    private static string MapName(byte mapId)
    {
        return mapId switch
        {
            0 => "The Skeld",
            1 => "MIRA HQ",
            2 => "Polus",
            3 => "ehT dlekS",
            4 => "The Airship",
            5 => "The Fungle",
            _ => "Mapa " + mapId.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
    }

    /// <summary>
    /// Builds the full HTML document for a match. <paramref name="mapImageBase64Png"/> is the raw
    /// base64 of a PNG with the map art — no <c>data:</c> prefix, the builder adds it — or null for
    /// a plain dark background. The image is stretched over the bounding box of the recorded
    /// positions; perfect alignment depends on how the caller crops the capture, which is an
    /// integration concern of the in-game share screen, not of this builder.
    /// </summary>
    internal static string Build(MatchRecord record, string? mapImageBase64Png, bool hideNames, bool hideChat)
    {
        ArgumentNullException.ThrowIfNull(record);

        // Filtering happens before a single byte is written: the viewer has no hidden copy of the
        // data to reveal, so a leak cannot be reverted by whoever receives the file.
        var filtered = MatchAnonymizer.Anonymize(record, hideNames, hideChat);

        string mapName = MapName(filtered.MapId);
        string title = filtered.HideAndSeek
            ? "Esconde-esconde — " + mapName
            : "Partida — " + mapName;

        var names = new Dictionary<byte, string>(filtered.Players.Count);
        foreach (var player in filtered.Players)
            names[player.Id] = player.Name;

        var payload = new
        {
            title,
            started = filtered.StartedUtc,
            durationMs = filtered.DurationMs,
            mapId = filtered.MapId,
            mapName,
            flipX = filtered.MapFlipX,
            seek = filtered.HideAndSeek,
            players = filtered.Players.Select(player => new
            {
                id = player.Id,
                n = player.Name,
                c = ColorFor(player.ColorId)
            }).ToList(),
            events = filtered.Events.Select(matchEvent => new
            {
                t = matchEvent.TimeMs,
                x = Describe(matchEvent, names)
            }).ToList(),
            frames = EncodeFrames(filtered.Frames),
            mapImage = string.IsNullOrEmpty(mapImageBase64Png) ? null : "data:image/png;base64," + mapImageBase64Png
        };

        string json = JsonSerializer.Serialize(payload, SerializerOptions);

        // The payload sits inside a <script> element, where the HTML parser scans for the closing
        // tag. Escaping every '<' as the six-character JSON escape sequence below — valid inside
        // string values and absent from JSON structure — makes the terminator literally impossible
        // regardless of chat content.
        json = json.Replace("<", "\\u003C");

        // A text file shared through messengers should end in the conventional trailing newline.
        // The raw-string template cannot represent one unambiguously, so append it explicitly.
        return Template
            .Replace("/*TITULO*/", System.Net.WebUtility.HtmlEncode(title))
            .Replace("/*DADOS*/", json) + "\n";
    }

    /// <summary>
    /// Relaxed escaping keeps accented pt-BR text as literal UTF-8 instead of six-byte unicode
    /// escape sequences — roughly half the size on chat-heavy matches — while the manual
    /// '&lt;' escape above covers the one sequence that matters inside a script element.
    /// </summary>
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static string ColorFor(int colorId)
    {
        return colorId >= 0 && colorId < ColorHex.Length ? ColorHex[colorId] : FallbackColor;
    }

    /// <summary>
    /// Packs each frame as a flat array: time at index 0, then four integers per position —
    /// id, x times 100, y times 100, flag bits (1 = dead, 2 = in vent). Flat integer arrays are
    /// the most compact shape JSON offers without a custom binary framing, and the viewer's
    /// interpolation loop reads them without allocating objects.
    /// </summary>
    private static List<int[]> EncodeFrames(IReadOnlyList<MatchFrame> frames)
    {
        var result = new List<int[]>(frames.Count);
        foreach (var frame in frames)
        {
            var packed = new int[1 + frame.Positions.Count * 4];
            packed[0] = frame.TimeMs;
            for (int i = 0; i < frame.Positions.Count; i++)
            {
                var position = frame.Positions[i];
                int offset = 1 + i * 4;
                packed[offset] = position.PlayerId;
                packed[offset + 1] = (int)Math.Round(position.X * 100f, MidpointRounding.AwayFromZero);
                packed[offset + 2] = (int)Math.Round(position.Y * 100f, MidpointRounding.AwayFromZero);
                packed[offset + 3] = (int)position.Flags;
            }

            result.Add(packed);
        }

        return result;
    }

    /// <summary>
    /// One-line pt-BR narrative for an event, written for people who never installed the mod:
    /// no internal enum names, no ids, just who did what. Unknown actors degrade to a neutral
    /// subject rather than disappearing, because a partial sentence ("matou Player 2" with no
    /// subject) reads as a rendering bug.
    /// </summary>
    private static string Describe(MatchEvent matchEvent, IReadOnlyDictionary<byte, string> names)
    {
        string Actor()
        {
            return names.TryGetValue(matchEvent.Actor, out string? name) ? name : "Alguém";
        }

        string Target()
        {
            return names.TryGetValue(matchEvent.Target, out string? name) ? name : "alguém";
        }

        bool TargetIsPlayer()
        {
            return names.ContainsKey(matchEvent.Target);
        }

        return matchEvent.Kind switch
        {
            MatchEventKind.MatchStart => "A partida começou",
            MatchEventKind.Kill => $"{Actor()} matou {Target()}",
            MatchEventKind.BodyReport => TargetIsPlayer()
                ? $"{Actor()} reportou o corpo de {Target()}"
                : $"{Actor()} reportou um corpo",
            MatchEventKind.EmergencyMeeting => $"{Actor()} convocou uma reunião de emergência",
            MatchEventKind.Vote => matchEvent.Target == MatchIds.Skipped
                ? $"{Actor()} pulou o voto"
                : TargetIsPlayer()
                    ? $"{Actor()} votou em {Target()}"
                    : $"{Actor()} votou",
            MatchEventKind.MeetingResult => TargetIsPlayer()
                ? $"{Target()} foi ejetado"
                : "Ninguém foi ejetado",
            MatchEventKind.Ejected => TargetIsPlayer()
                ? $"{Target()} foi ejetado"
                : "Alguém foi ejetado",
            MatchEventKind.MeetingEnd => "A reunião terminou",
            MatchEventKind.VentEnter => $"{Actor()} entrou em um duto",
            MatchEventKind.VentExit => $"{Actor()} saiu de um duto",
            MatchEventKind.SabotageStart => "Uma sabotagem começou",
            MatchEventKind.SabotageEnd => "A sabotagem foi resolvida",
            MatchEventKind.Disconnect => $"{Actor()} desconectou",
            MatchEventKind.Shapeshift => TargetIsPlayer()
                ? $"{Actor()} se transformou em {Target()}"
                : $"{Actor()} se transformou",
            MatchEventKind.ShapeshiftRevert => $"{Actor()} voltou à forma original",
            MatchEventKind.Vanish => $"{Actor()} ficou invisível",
            MatchEventKind.Appear => $"{Actor()} reapareceu",
            MatchEventKind.Protect => $"{Actor()} protegeu {Target()}",
            MatchEventKind.KillBlocked => TargetIsPlayer()
                ? $"Um ataque contra {Target()} foi bloqueado"
                : "Um ataque foi bloqueado",
            MatchEventKind.TasksDone => "A tripulação concluiu as tarefas",
            MatchEventKind.ChatMessage => $"{Actor()}: {matchEvent.Text}",
            MatchEventKind.TaskComplete => $"{Actor()} concluiu uma tarefa",
            MatchEventKind.DoorOpen => $"{Actor()} abriu uma porta",
            MatchEventKind.DoorClose => $"{Actor()} fechou uma porta",
            MatchEventKind.SystemUseStart => $"{Actor()} começou a usar {SystemName(matchEvent.Value)}",
            MatchEventKind.SystemUseEnd => $"{Actor()} parou de usar {SystemName(matchEvent.Value)}",
            _ => "Algo aconteceu"
        };
    }

    private static string SystemName(int value)
    {
        return (MatchSystemKind)value switch
        {
            MatchSystemKind.AdminMap => "o mapa da administração",
            MatchSystemKind.SecurityCameras => "as câmeras de segurança",
            MatchSystemKind.Vitals => "o painel de vitais",
            MatchSystemKind.Doorlog => "o registro de portas",
            MatchSystemKind.SabotageMap => "o mapa de sabotagem",
            MatchSystemKind.Binoculars => "os binóculos",
            MatchSystemKind.Zipline => "a tirolesa",
            _ => "um sistema"
        };
    }

    /// <summary>
    /// The whole viewer — markup, style and player logic — as one template with two tokens:
    /// <c>/*TITULO*/</c> for the page title and <c>/*DADOS*/</c> for the JSON payload. The tokens
    /// are comment-shaped so the template stays syntactically plausible to editors, and the
    /// replacement is plain string substitution because the payload is data, not code.
    /// Coordinates travel in centi-units (x×100 integers), so the JavaScript never scales back:
    /// the viewport math simply treats one unit as one centi-unit and the crewmate radius is 45.
    /// The playback rules embedded in the script — linear interpolation except across teleports
    /// longer than 2.5 world units or flag changes, and a three-second event box — mirror
    /// <see cref="MatchPlayback"/> by hand, because a browser page cannot reference this assembly;
    /// if the in-game rules ever change, the template must change with them.
    /// </summary>
    private const string Template = """
<!DOCTYPE html>
<html lang="pt-BR">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
<title>/*TITULO*/</title>
<style>
:root{color-scheme:dark}
*{box-sizing:border-box}
body{margin:0;background:#0b0f14;color:#e6edf3;font-family:system-ui,-apple-system,"Segoe UI",Roboto,sans-serif;display:flex;flex-direction:column;align-items:center}
header{padding:14px 16px 6px;text-align:center}
h1{font-size:1.2rem;margin:0;font-weight:600}
#sub{font-size:.85rem;color:#8b949e;margin-top:5px}
#stage{position:relative;width:min(100%,980px);padding:0 8px}
canvas{display:block;width:100%;background:#05080d;border-radius:12px;border:1px solid #21262d}
#evento{position:absolute;left:50%;bottom:14px;transform:translateX(-50%);background:rgba(11,15,20,.88);border:1px solid #30363d;border-radius:10px;padding:9px 16px;font-size:.95rem;line-height:1.3;max-width:92%;text-align:center;pointer-events:none;opacity:0;transition:opacity .25s;z-index:2}
#evento.vis{opacity:1}
#controls{width:min(100%,980px);padding:10px 8px 4px;display:flex;flex-wrap:wrap;gap:10px;align-items:center;justify-content:center}
button{min-width:48px;min-height:44px;border-radius:10px;border:1px solid #30363d;background:#161b22;color:#e6edf3;font-size:1.05rem;padding:8px 14px;cursor:pointer;touch-action:manipulation}
button:active{transform:scale(.95)}
button.on{background:#1f6feb;border-color:#1f6feb;color:#fff}
#play{font-size:1.15rem;min-width:60px}
#seek{flex:1 1 100%;height:34px;accent-color:#1f6feb;cursor:pointer}
#clock{font-variant-numeric:tabular-nums;font-size:.92rem;color:#8b949e;min-width:104px;text-align:center}
#legend{width:min(100%,980px);padding:6px 8px 20px;display:flex;flex-wrap:wrap;gap:8px;justify-content:center}
.chip{display:flex;align-items:center;gap:7px;background:#161b22;border:1px solid #30363d;border-radius:999px;padding:6px 12px;font-size:.84rem}
.dot{width:12px;height:12px;border-radius:50%;flex:none}
footer{color:#586069;font-size:.72rem;padding:0 8px 18px;text-align:center}
</style>
</head>
<body>
<header>
<h1>/*TITULO*/</h1>
<div id="sub"></div>
</header>
<div id="stage">
<canvas id="cv" width="960" height="600"></canvas>
<div id="evento" role="status"></div>
</div>
<div id="controls">
<button id="play" aria-label="Reproduzir ou pausar">▶</button>
<button id="s1" class="spd on" aria-label="Velocidade normal">1×</button>
<button id="s2" class="spd" aria-label="Velocidade dupla">2×</button>
<button id="s4" class="spd" aria-label="Velocidade quádrupla">4×</button>
<span id="clock">0:00 / 0:00</span>
<input id="seek" type="range" min="0" max="1000" value="0" step="100" aria-label="Barra de tempo">
</div>
<div id="legend"></div>
<footer>Compartilhado com HoryTweaks</footer>
<script>
"use strict";
const DATA = /*DADOS*/;
(function () {
const SNAP2 = 250 * 250; // teleporte: 2,5 unidades, em centi-unidades ao quadrado
const EVBOX = 3000;
const frames = DATA.frames || [];
const events = DATA.events || [];
const playersById = {};
(DATA.players || []).forEach(function (p) { playersById[p.id] = p; });

if (DATA.flipX) {
  for (const f of frames) {
    for (let i = 1; i + 3 < f.length; i += 4) f[i + 1] = -f[i + 1];
  }
}

let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity;
for (const f of frames) {
  for (let i = 1; i + 3 < f.length; i += 4) {
    const x = f[i + 1], y = f[i + 2];
    if (x < minX) minX = x;
    if (x > maxX) maxX = x;
    if (y < minY) minY = y;
    if (y > maxY) maxY = y;
  }
}
if (minX > maxX) { minX = -1000; maxX = 1000; minY = -700; maxY = 700; }
minX -= 150; maxX += 150; minY -= 150; maxY += 150;

const dur = Math.max(DATA.durationMs | 0, frames.length ? frames[frames.length - 1][0] : 0);
const cv = document.getElementById("cv");
const ctx = cv.getContext("2d");
const box = document.getElementById("evento");
const playBtn = document.getElementById("play");
const seek = document.getElementById("seek");
const clock = document.getElementById("clock");
seek.max = dur;

const aspect = (maxX - minX) / (maxY - minY);
if (isFinite(aspect) && aspect > 0) cv.style.aspectRatio = String(Math.min(Math.max(aspect, 0.5), 3));

const legend = document.getElementById("legend");
(DATA.players || []).forEach(function (p) {
  const chip = document.createElement("span");
  chip.className = "chip";
  const dot = document.createElement("span");
  dot.className = "dot";
  dot.style.background = p.c;
  chip.appendChild(dot);
  chip.appendChild(document.createTextNode(p.n));
  legend.appendChild(chip);
});

const subParts = [];
if (DATA.mapName) subParts.push(DATA.mapName);
if (DATA.started) {
  const d = new Date(DATA.started);
  if (!isNaN(d.getTime())) subParts.push(d.toLocaleString("pt-BR", { dateStyle: "long", timeStyle: "short" }));
}
document.getElementById("sub").textContent = subParts.join(" · ");

let mapImg = null;
if (DATA.mapImage) {
  mapImg = new Image();
  mapImg.src = DATA.mapImage;
}

let tNow = 0;
let playing = false;
let speed = 1;
let lastTs = null;

function fmt(ms) {
  const s = Math.max(0, Math.floor(ms / 1000));
  return Math.floor(s / 60) + ":" + String(s % 60).padStart(2, "0");
}

function frameIndexAt(t) {
  let lo = 0, hi = frames.length - 1, res = -1;
  while (lo <= hi) {
    const mid = (lo + hi) >> 1;
    if (frames[mid][0] <= t) { res = mid; lo = mid + 1; } else hi = mid - 1;
  }
  return res;
}

function sample(t) {
  const idx = frameIndexAt(t);
  if (idx < 0) return [];
  const a = frames[idx];
  const b = idx + 1 < frames.length ? frames[idx + 1] : null;
  const out = [];
  const na = (a.length - 1) / 4;
  const nb = b ? (b.length - 1) / 4 : 0;
  for (let k = 0; k < na; k++) {
    const i = 1 + k * 4;
    const id = a[i], bits = a[i + 3];
    let x = a[i + 1], y = a[i + 2];
    if (b) {
      const span = b[0] - a[0];
      if (span > 0) {
        for (let m = 0; m < nb; m++) {
          const j = 1 + m * 4;
          if (b[j] !== id) continue;
          if (b[j + 3] === bits) {
            const dx = b[j + 1] - x, dy = b[j + 2] - y;
            if (dx * dx + dy * dy <= SNAP2) {
              const tt = Math.min(1, Math.max(0, (t - a[0]) / span));
              x += dx * tt;
              y += dy * tt;
            }
          }
          break;
        }
      }
    }
    out.push({ id: id, x: x, y: y, bits: bits });
  }
  return out;
}

function eventIndexAt(t) {
  let lo = 0, hi = events.length - 1, res = -1;
  while (lo <= hi) {
    const mid = (lo + hi) >> 1;
    if (events[mid].t <= t) { res = mid; lo = mid + 1; } else hi = mid - 1;
  }
  return res;
}

function resize() {
  const dpr = window.devicePixelRatio || 1;
  const w = Math.round(cv.clientWidth * dpr);
  const h = Math.round(cv.clientHeight * dpr);
  if (w > 0 && h > 0 && (cv.width !== w || cv.height !== h)) {
    cv.width = w;
    cv.height = h;
  }
}

function draw() {
  resize();
  const ww = maxX - minX, wh = maxY - minY;
  const scale = Math.min(cv.width / ww, cv.height / wh);
  const ox = (cv.width - ww * scale) / 2;
  const oy = (cv.height - wh * scale) / 2;
  const px = function (x) { return ox + (x - minX) * scale; };
  const py = function (y) { return oy + (maxY - y) * scale; };
  const dpr = window.devicePixelRatio || 1;

  ctx.fillStyle = "#05080d";
  ctx.fillRect(0, 0, cv.width, cv.height);

  if (mapImg && mapImg.complete && mapImg.naturalWidth > 0) {
    ctx.drawImage(mapImg, px(minX), py(maxY), ww * scale, wh * scale);
    ctx.fillStyle = "rgba(5,8,13,0.30)";
    ctx.fillRect(px(minX), py(maxY), ww * scale, wh * scale);
  }

  const positions = sample(tNow);
  for (const p of positions) {
    if (p.bits & 2) continue; // dentro do duto: não desenha
    const pl = playersById[p.id];
    const cx = px(p.x), cy = py(p.y);
    const r = Math.max(45 * scale, 4 * dpr);
    const dead = (p.bits & 1) !== 0;
    ctx.globalAlpha = dead ? 0.5 : 1;
    ctx.beginPath();
    ctx.arc(cx, cy, r, 0, Math.PI * 2);
    ctx.fillStyle = pl ? pl.c : "#8E9AAF";
    ctx.fill();
    ctx.lineWidth = Math.max(1.5, 1.5 * dpr);
    ctx.strokeStyle = "rgba(0,0,0,0.55)";
    ctx.stroke();
    if (dead) {
      ctx.globalAlpha = 0.95;
      ctx.strokeStyle = "#ff5555";
      ctx.lineWidth = Math.max(2, 2 * dpr);
      ctx.beginPath();
      ctx.moveTo(cx - r * 0.7, cy - r * 0.7);
      ctx.lineTo(cx + r * 0.7, cy + r * 0.7);
      ctx.moveTo(cx + r * 0.7, cy - r * 0.7);
      ctx.lineTo(cx - r * 0.7, cy + r * 0.7);
      ctx.stroke();
    }
    if (pl) {
      const fs = Math.max(11, 11 * dpr);
      ctx.font = "600 " + fs + "px system-ui, sans-serif";
      ctx.textAlign = "center";
      ctx.textBaseline = "bottom";
      ctx.lineWidth = Math.max(3, 3 * dpr);
      ctx.strokeStyle = "rgba(0,0,0,0.8)";
      ctx.strokeText(pl.n, cx, cy - r - 2 * dpr);
      ctx.fillStyle = "#f0f3f6";
      ctx.fillText(pl.n, cx, cy - r - 2 * dpr);
    }
    ctx.globalAlpha = 1;
  }
}

function updateUi() {
  seek.value = Math.round(tNow);
  clock.textContent = fmt(tNow) + " / " + fmt(dur);
  const ei = eventIndexAt(tNow);
  if (ei >= 0 && tNow - events[ei].t <= EVBOX) {
    if (box.textContent !== events[ei].x) box.textContent = events[ei].x;
    box.classList.add("vis");
  } else {
    box.classList.remove("vis");
  }
}

function setPlaying(next) {
  playing = next;
  if (playing && tNow >= dur) tNow = 0;
  playBtn.textContent = playing ? "⏸" : "▶";
}

playBtn.addEventListener("click", function () { setPlaying(!playing); });

document.querySelectorAll(".spd").forEach(function (btn) {
  btn.addEventListener("click", function () {
    speed = Number(btn.id.slice(1));
    document.querySelectorAll(".spd").forEach(function (other) {
      other.classList.toggle("on", other === btn);
    });
  });
});

seek.addEventListener("input", function () {
  tNow = Number(seek.value);
});

window.addEventListener("keydown", function (ev) {
  const tag = (document.activeElement && document.activeElement.tagName) || "";
  if (/INPUT|BUTTON/.test(tag)) return;
  if (ev.code === "Space") {
    ev.preventDefault();
    setPlaying(!playing);
  } else if (ev.code === "ArrowLeft") {
    tNow = Math.max(0, tNow - 5000);
  } else if (ev.code === "ArrowRight") {
    tNow = Math.min(dur, tNow + 5000);
  }
});

function tick(ts) {
  if (lastTs == null) lastTs = ts;
  const dt = ts - lastTs;
  lastTs = ts;
  if (playing) {
    tNow += dt * speed;
    if (tNow >= dur) {
      tNow = dur;
      setPlaying(false);
    }
  }
  draw();
  updateUi();
  requestAnimationFrame(tick);
}

requestAnimationFrame(tick);
})();
</script>
</body>
</html>
""";
}
