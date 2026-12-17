"""Renders the M3MAR ("معمار" — Master Architect) logo ("The Keystone Arch"):

Story told by the mark:
  1. Three nested pointed architectural arches (قنطرة / معمار — echoing the "3" in M3MAR
     and centuries of classical Arabic/Islamic & contemporary architectural vaulting)
     springing cleanly from a precision horizontal datum plane.
  2. Cardinal blueprint axis ticks framing the arch crown and springing datum, symbolizing
     millimeter precision — every line, dot, and element placed deliberately.
  3. Dual horizontal bridge conduits entering from left (Codex AI neural pulse) and
     right (Revit BIM structural grid) converging onto a sculpted geometric keystone
     diamond at the focal heart of the arch.

Pure Python + NumPy analytical SDF rasteriser — crisp anti-aliased vector precision at
every size from 16x16 Windows tray icon up to 512x512 Retina PNG.
Run: python tools/make_logo.py
"""
import math
import struct
import zlib
from pathlib import Path

import numpy as np

OUT = Path(__file__).resolve().parent.parent / "assets"
CX, CY = 256.0, 256.0

# Three stepped pointed arches: (half_span, spring_y, apex_y, base_y, stroke_width, opacity)
# Optically centered vertically in 512x512 with a crisp negative-space equatorial channel at KEYSTONE_Y!
ARCHES = [
    (76.0,  280.0, 162.0, 396.0, 15.0, 1.00),  # Inner core arch: pure luminous white
    (116.0, 286.0, 122.0, 396.0, 13.0, 0.56),  # Middle vault echo
    (156.0, 292.0,  84.0, 396.0, 11.0, 0.26),  # Outer monumental envelope
]

BASELINE_Y = 396.0
KEYSTONE_Y = 286.0
CHANNEL_HALF_GAP = 32.0  # Clean negative-space channel carved through all 3 arch jambs!
KEYSTONE_R = 21.0
CORE_DOT_R = 8.5


def pointed_arch_upper(half_span: float, spring_y: float, apex_y: float, n_arc: int = 80) -> np.ndarray:
    """Upper pointed arch crown from the top edge of the equatorial channel up to the apex and back down."""
    h = spring_y - apex_y
    w = half_span
    R = (w * w + h * h) / (2.0 * w)
    d = R - w
    channel_top = KEYSTONE_Y - CHANNEL_HALF_GAP

    def half(side: int) -> np.ndarray:
        xc = CX - side * d
        yc = spring_y
        a_apex = math.atan2(apex_y - yc, CX - xc)
        if side < 0 and a_apex < 0:
            a_apex += 2.0 * math.pi

        # Start from y = channel_top (intersecting the circular arc cleanly above spring_y!)
        dy = channel_top - yc  # negative (above spring_y)
        sin_a = max(-0.98, min(0.98, dy / R))
        if side > 0:
            a_start = math.asin(sin_a)  # negative angle near 0
            angles = np.linspace(a_start, a_apex, n_arc)
        else:
            a_start = math.pi - math.asin(sin_a)  # angle slightly > pi
            angles = np.linspace(a_start, a_apex, n_arc)

        pts = [(xc + R * math.cos(a), yc + R * math.sin(a)) for a in angles]
        return np.array(pts, dtype=np.float64)

    left = half(-1)
    right = half(+1)[::-1]
    return np.vstack([left, right[1:]])


def pointed_arch_legs(half_span: float, base_y: float) -> tuple[np.ndarray, np.ndarray]:
    """Lower vertical foundation piers below the equatorial channel down to the architectural datum."""
    y_top = KEYSTONE_Y + CHANNEL_HALF_GAP
    left_leg = np.array([[CX - half_span, y_top], [CX - half_span, base_y]], dtype=np.float64)
    right_leg = np.array([[CX + half_span, y_top], [CX + half_span, base_y]], dtype=np.float64)
    return left_leg, right_leg


def datum_baseline() -> tuple[np.ndarray, np.ndarray]:
    """Crisp architectural ground datum split symmetrically around the central plumb axis."""
    left = np.array([[76.0, BASELINE_Y], [222.0, BASELINE_Y]], dtype=np.float64)
    right = np.array([[290.0, BASELINE_Y], [436.0, BASELINE_Y]], dtype=np.float64)
    return left, right


def bridge_conduits() -> tuple[np.ndarray, np.ndarray]:
    """Left (Codex AI neural pulse) & Right (Revit BIM precision horizon) inside the clean channel."""
    # Smooth damped architectural wave on left collapsing right into the keystone
    xs = np.linspace(72.0, 214.0, 80)
    t = (xs - 72.0) / (214.0 - 72.0)
    env = np.sin(math.pi * np.clip(t * 1.08, 0.0, 1.0)) * ((1.0 - t) ** 1.15)
    ys = KEYSTONE_Y - 22.0 * env * np.sin(t * 2.5 * math.pi)
    left = np.column_stack([xs, ys])

    # Razor-clean architectural horizon line exiting right to Revit
    right = np.array([
        [298.0, KEYSTONE_Y],
        [440.0, KEYSTONE_Y],
    ], dtype=np.float64)
    return left, right


def keystone_diamond() -> np.ndarray:
    """Architectural keystone diamond centered at (CX, KEYSTONE_Y)."""
    r = KEYSTONE_R
    return np.array([
        [CX, KEYSTONE_Y - r * 1.25],
        [CX + r, KEYSTONE_Y],
        [CX, KEYSTONE_Y + r * 1.25],
        [CX - r, KEYSTONE_Y],
        [CX, KEYSTONE_Y - r * 1.25],
    ], dtype=np.float64)


def drafting_ticks() -> list[np.ndarray]:
    """Minimal cardinal blueprint axis finials (crown plumb + datum plumb) — zero clutter."""
    return [
        np.array([[CX, 48.0], [CX, 64.0]], dtype=np.float64),
        np.array([[CX, BASELINE_Y - 12.0], [CX, BASELINE_Y + 24.0]], dtype=np.float64),
    ]


def poly_to_svg(pts: np.ndarray) -> str:
    return "M " + " L ".join(f"{x:.1f} {y:.1f}" for x, y in pts)


def build_svg(size: int = 512, active: bool = False) -> str:
    accent = "#F5B841" if active else "#FFFFFF"
    rim = "#5C4315" if active else "#1D2127"
    elems = []

    # 1. Three stepped pointed architectural arches (outer -> inner) with clean equatorial channel
    for idx in reversed(range(len(ARCHES))):
        hs, sy, ay, by, sw, op = ARCHES[idx]
        crown = pointed_arch_upper(hs, sy, ay, n_arc=64)
        lleg, rleg = pointed_arch_legs(hs, by)
        for seg in (crown, lleg, rleg):
            elems.append(
                f'<path class="arch-{idx}" d="{poly_to_svg(seg)}" stroke="#FFFFFF" stroke-width="{sw:.1f}" opacity="{op:.2f}"/>'
            )

    # 2. Ground datum baseline
    dl, dr = datum_baseline()
    elems.append(f'<path d="{poly_to_svg(dl)}" stroke="#FFFFFF" stroke-width="10.5" opacity="0.58"/>')
    elems.append(f'<path d="{poly_to_svg(dr)}" stroke="#FFFFFF" stroke-width="10.5" opacity="0.58"/>')

    # 3. Drafting crosshair ticks
    for t in drafting_ticks():
        elems.append(f'<path d="{poly_to_svg(t)}" stroke="{accent}" stroke-width="8.5" opacity="0.72"/>')

    # 4. Codex -> Keystone -> Revit bridge conduits
    cl, cr = bridge_conduits()
    elems.append(f'<path d="{poly_to_svg(cl)}" stroke="{accent}" stroke-width="12.5" opacity="1.00"/>')
    elems.append(f'<path d="{poly_to_svg(cr)}" stroke="#FFFFFF" stroke-width="12.5" opacity="1.00"/>')

    # 5. Keystone diamond & luminous heart node
    kd = keystone_diamond()
    elems.append(f'<path d="{poly_to_svg(kd)}" stroke="{accent}" stroke-width="11.5" fill="#000000" opacity="1.00"/>')
    elems.append(f'<circle cx="{CX:.1f}" cy="{KEYSTONE_Y:.1f}" r="{CORE_DOT_R:.1f}" fill="{accent}" stroke="none"/>')

    # 6. Small precision node dots at bridge terminals
    elems.append(f'<circle cx="72.0" cy="{KEYSTONE_Y:.1f}" r="8.5" fill="{accent}" stroke="none"/>')
    elems.append(f'<circle cx="440.0" cy="{KEYSTONE_Y:.1f}" r="8.5" fill="#FFFFFF" stroke="none"/>')

    body = "\n    ".join(elems)
    return (
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512" width="{size}" height="{size}">\n'
        f'  <rect width="512" height="512" rx="112" fill="#000000"/>\n'
        f'  <rect x="3" y="3" width="506" height="506" rx="109" fill="none" stroke="{rim}" stroke-width="6"/>\n'
        f'  <g fill="none" stroke-linecap="round" stroke-linejoin="round">\n'
        f'    {body}\n'
        f'  </g>\n'
        f'</svg>\n'
    )


def stroke_alpha(pts_grid: np.ndarray, poly: np.ndarray, width: float, size: int) -> np.ndarray:
    a, b = poly[:-1], poly[1:]
    best = np.full(len(pts_grid), 1e9, dtype=np.float64)
    for j in range(0, len(a), 32):
        aa, bb = a[j:j + 32], b[j:j + 32]
        ab = bb - aa
        ap = pts_grid[:, None, :] - aa[None]
        denom = (ab * ab).sum(-1)[None] + 1e-9
        t = np.clip((ap * ab[None]).sum(-1) / denom, 0.0, 1.0)
        dd = np.linalg.norm(ap - t[..., None] * ab[None], axis=-1).min(axis=1)
        best = np.minimum(best, dd)
    return np.clip(width / 2.0 - best + 0.5, 0.0, 1.0).reshape(size, size)


def blend_rgb(img: np.ndarray, alpha: np.ndarray, rgb: tuple[float, float, float]) -> None:
    for c in range(3):
        img[..., c] = img[..., c] * (1.0 - alpha) + alpha * rgb[c]


def raster(size: int, active: bool = False) -> np.ndarray:
    k = size / 512.0
    yy, xx = np.mgrid[0:size, 0:size] + 0.5
    img = np.zeros((size, size, 4), dtype=np.float64)

    # Rounded obsidian tile + crisp rim
    r = 112.0 * k
    cx = np.clip(xx, r, size - r)
    cy = np.clip(yy, r, size - r)
    d = np.hypot(xx - cx, yy - cy)
    tile = np.clip(r - d + 0.5, 0.0, 1.0)
    img[..., 3] = tile

    rim_w = max(k * 6.0, 1.0)
    border = np.clip(rim_w / 2.0 - np.abs(d - (r - 3.0 * k)) + 0.5, 0.0, 1.0) * tile
    rim_rgb = (92.0 / 255.0, 67.0 / 255.0, 21.0 / 255.0) if active else (29.0 / 255.0, 33.0 / 255.0, 39.0 / 255.0)
    blend_rgb(img, border, rim_rgb)

    white = (1.0, 1.0, 1.0)
    gold = (245.0 / 255.0, 184.0 / 255.0, 65.0 / 255.0) if active else white

    pts_grid = np.column_stack([xx.ravel(), yy.ravel()])
    arches = ARCHES if size >= 48 else (ARCHES[:2] if size >= 24 else ARCHES[:1])
    boost = 1.48 if size <= 24 else (1.24 if size <= 48 else 1.0)

    # 1. Arches (outer -> inner) with clean negative-space equatorial channel
    for idx in reversed(range(len(arches))):
        hs, sy, ay, by, sw, op = arches[idx]
        w = max(sw * k * boost, 1.5 if size <= 24 else 1.1)
        crown = pointed_arch_upper(hs, sy, ay, n_arc=72)
        lleg, rleg = pointed_arch_legs(hs, by)
        for seg in (crown, lleg, rleg):
            alpha = stroke_alpha(pts_grid, seg * k, w, size) * op * tile
            blend_rgb(img, alpha, white)

    # 2. Ground datum baseline
    if size >= 24:
        dl, dr = datum_baseline()
        w_base = max(10.5 * k * boost, 1.1)
        for seg in (dl, dr):
            alpha = stroke_alpha(pts_grid, seg * k, w_base, size) * 0.58 * tile
            blend_rgb(img, alpha, white)

    # 3. Blueprint drafting ticks
    if size >= 48:
        w_tick = max(8.5 * k * boost, 1.0)
        for seg in drafting_ticks():
            alpha = stroke_alpha(pts_grid, seg * k, w_tick, size) * 0.72 * tile
            blend_rgb(img, alpha, gold)

    # 4. Codex -> Revit bridge conduits
    cl, cr = bridge_conduits()
    w_cond = max(12.5 * k * boost, 1.5 if size <= 24 else 1.15)
    blend_rgb(img, stroke_alpha(pts_grid, cl * k, w_cond, size) * tile, gold)
    blend_rgb(img, stroke_alpha(pts_grid, cr * k, w_cond, size) * tile, white)

    # 5. Keystone diamond mask (pure black interior) + stroke + luminous center dot
    rx = KEYSTONE_R * k
    ry = KEYSTONE_R * 1.25 * k
    diam_dist = np.abs(xx - CX * k) / max(rx, 1e-6) + np.abs(yy - KEYSTONE_Y * k) / max(ry, 1e-6)
    diam_fill = np.clip((1.0 - diam_dist) * min(rx, ry) + 0.5, 0.0, 1.0) * tile
    blend_rgb(img, diam_fill, (0.0, 0.0, 0.0))

    w_key = max(11.5 * k * boost, 1.5 if size <= 24 else 1.15)
    kd_alpha = stroke_alpha(pts_grid, keystone_diamond() * k, w_key, size) * tile
    blend_rgb(img, kd_alpha, gold)

    dot_r = max(CORE_DOT_R * k * (1.3 if size <= 32 else 1.0), 1.3)
    dot = np.clip(dot_r - np.hypot(xx - CX * k, yy - KEYSTONE_Y * k) + 0.5, 0.0, 1.0) * tile
    blend_rgb(img, dot, gold)

    # 6. Bridge terminal dots
    if size >= 32:
        tr = max(8.5 * k, 1.2)
        d_left = np.clip(tr - np.hypot(xx - 72.0 * k, yy - KEYSTONE_Y * k) + 0.5, 0.0, 1.0) * tile
        d_right = np.clip(tr - np.hypot(xx - 440.0 * k, yy - KEYSTONE_Y * k) + 0.5, 0.0, 1.0) * tile
        blend_rgb(img, d_left, gold)
        blend_rgb(img, d_right, white)

    return (np.clip(img, 0.0, 1.0) * 255.0).astype(np.uint8)


def png(rgba: np.ndarray) -> bytes:
    h, w, _ = rgba.shape
    raw = b"".join(b"\x00" + rgba[y].tobytes() for y in range(h))

    def chunk(tag: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    return (
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
        + chunk(b"IDAT", zlib.compress(raw, 9))
        + chunk(b"IEND", b"")
    )


def ico(sizes: list[int], active: bool = False) -> bytes:
    imgs = [png(raster(s, active=active)) for s in sizes]
    head = struct.pack("<HHH", 0, 1, len(imgs))
    off = 6 + 16 * len(imgs)
    dirs = b""
    for s, data in zip(sizes, imgs):
        dirs += struct.pack("<BBBBHHII", s % 256, s % 256, 0, 0, 1, 32, len(data), off)
        off += len(data)
    return head + dirs + b"".join(imgs)


def build_banner_svg() -> str:
    """Wide obsidian GitHub hero banner."""
    # Inline a scaled version of the active emblem
    arches_svg = []
    for idx in reversed(range(len(ARCHES))):
        hs, sy, ay, by, sw, op = ARCHES[idx]
        crown = pointed_arch_upper(hs, sy, ay, n_arc=64)
        lleg, rleg = pointed_arch_legs(hs, by)
        for seg in (crown, lleg, rleg):
            arches_svg.append(
                f'<path d="{poly_to_svg(seg)}" stroke="#FFFFFF" stroke-width="{sw:.1f}" opacity="{op:.2f}"/>'
            )
    dl, dr = datum_baseline()
    cl, cr = bridge_conduits()
    kd = keystone_diamond()
    ticks = "".join(
        f'<path d="{poly_to_svg(t)}" stroke="#F5B841" stroke-width="8.5" opacity="0.72"/>'
        for t in drafting_ticks()
    )
    emblem = (
        "".join(arches_svg)
        + f'<path d="{poly_to_svg(dl)}" stroke="#FFFFFF" stroke-width="10.5" opacity="0.58"/>'
        + f'<path d="{poly_to_svg(dr)}" stroke="#FFFFFF" stroke-width="10.5" opacity="0.58"/>'
        + ticks
        + f'<path d="{poly_to_svg(cl)}" stroke="#F5B841" stroke-width="12.5"/>'
        + f'<path d="{poly_to_svg(cr)}" stroke="#FFFFFF" stroke-width="12.5"/>'
        + f'<path d="{poly_to_svg(kd)}" stroke="#F5B841" stroke-width="11.5" fill="#030406"/>'
        + f'<circle cx="{CX:.1f}" cy="{KEYSTONE_Y:.1f}" r="{CORE_DOT_R:.1f}" fill="#F5B841" stroke="none"/>'
        + f'<circle cx="72.0" cy="{KEYSTONE_Y:.1f}" r="8.5" fill="#F5B841" stroke="none"/>'
        + f'<circle cx="440.0" cy="{KEYSTONE_Y:.1f}" r="8.5" fill="#FFFFFF" stroke="none"/>'
    )
    return f"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1280 340" width="1280" height="340">
  <defs>
    <linearGradient id="bg" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0%" stop-color="#030406"/>
      <stop offset="100%" stop-color="#090B0E"/>
    </linearGradient>
    <radialGradient id="glow" cx="18%" cy="50%" r="36%">
      <stop offset="0%" stop-color="#F5B841" stop-opacity="0.16"/>
      <stop offset="100%" stop-color="#F5B841" stop-opacity="0"/>
    </radialGradient>
  </defs>
  <rect width="1280" height="340" rx="28" fill="url(#bg)"/>
  <rect width="1280" height="340" rx="28" fill="url(#glow)"/>
  <rect x="2" y="2" width="1276" height="336" rx="26" fill="none" stroke="#191D24" stroke-width="2"/>
  <!-- Architectural drafting hairlines -->
  <g stroke="#191D24" stroke-width="1" opacity="0.7">
    <line x1="0" y1="84" x2="1280" y2="84"/>
    <line x1="0" y1="256" x2="1280" y2="256"/>
    <line x1="360" y1="0" x2="360" y2="340"/>
  </g>
  <!-- Emblem tile -->
  <g transform="translate(86, 46) scale(0.485)">
    <rect width="512" height="512" rx="112" fill="#000000"/>
    <rect x="3" y="3" width="506" height="506" rx="109" fill="none" stroke="#2A2418" stroke-width="6"/>
    <g fill="none" stroke-linecap="round" stroke-linejoin="round">
      {emblem}
    </g>
  </g>
  <!-- Wordmark -->
  <text x="404" y="138" fill="#F5B841" font-family="Cascadia Mono, Consolas, monospace" font-size="16" font-weight="600" letter-spacing="4">CODEX ↔ AUTODESK REVIT 2020–2026 · AMIRIFY FUSION</text>
  <text x="400" y="210" fill="#F4F6F9" font-family="Segoe UI Variable Display, Segoe UI, sans-serif" font-size="74" font-weight="700" letter-spacing="4">M3MAR</text>
  <text x="716" y="206" fill="#F5B841" font-family="Segoe UI, Tahoma, sans-serif" font-size="46" font-weight="600" opacity="0.92">معمار</text>
  <text x="404" y="256" fill="#8B94A4" font-family="Segoe UI, sans-serif" font-size="20">Rust + C# Precision Bridge · Shadow-World Simulator · 5-Mind Codex Studio · BIM→Amirify Graph</text>
  <!-- Badges -->
  <g font-family="Cascadia Mono, Consolas, monospace" font-size="13">
    <rect x="404" y="280" width="156" height="30" rx="10" fill="#0B0E12" stroke="#F5B841" stroke-width="1"/>
    <text x="482" y="300" fill="#F5B841" text-anchor="middle">SHADOW-WORLD SIM</text>
    <rect x="572" y="280" width="166" height="30" rx="10" fill="#0B0E12" stroke="#2EF2C8" stroke-width="1"/>
    <text x="655" y="300" fill="#2EF2C8" text-anchor="middle">REVIT 2020–2026</text>
    <rect x="750" y="280" width="168" height="30" rx="10" fill="#0B0E12" stroke="#38BDF8" stroke-width="1"/>
    <text x="834" y="300" fill="#38BDF8" text-anchor="middle">BIM→AMIRIFY GRAPH</text>
    <rect x="930" y="280" width="134" height="30" rx="10" fill="#0B0E12" stroke="#272D37" stroke-width="1"/>
    <text x="997" y="300" fill="#F4F6F9" text-anchor="middle">العربية / EN</text>
  </g>
</svg>
"""


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "logo.svg").write_text(build_svg(512, active=False), encoding="utf-8")
    (OUT / "logo-active.svg").write_text(build_svg(512, active=True), encoding="utf-8")
    (OUT / "logo.png").write_bytes(png(raster(512, active=False)))
    (OUT / "logo-active.png").write_bytes(png(raster(512, active=True)))
    (OUT / "m3mar.ico").write_bytes(ico([16, 24, 32, 48, 64, 128, 256], active=False))
    (OUT / "m3mar-active.ico").write_bytes(ico([16, 24, 32, 48, 64, 128, 256], active=True))
    (OUT / "banner.svg").write_text(build_banner_svg(), encoding="utf-8")
    print("M3MAR Keystone Arch logo assets written to", OUT)
