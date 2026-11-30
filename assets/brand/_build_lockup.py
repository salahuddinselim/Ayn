"""Generate an outlined (font-independent) lockup SVG for Ayn.

Uses fontTools to convert the Latin wordmarks to path outlines so the
delivered SVG has no live <text> and renders identically everywhere.
The Arabic "__" is expressed by the eye glyph itself (ع = "the eye"),
not by rendered font text.
"""

from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools.pens.svgPathPen import SVGPathPen

HERE = Path(__file__).resolve().parent
FONT = Path(r"C:\Windows\Fonts\arialbd.ttf")


def outline(text: str, size: float, x: float, y: float, font: TTFont) -> str:
    cmap = font.getBestCmap()
    glyphset = font.getGlyphSet()
    upem = font["head"].unitsPerEm
    scale = size / upem
    pen = SVGPathPen(glyphset)
    cursor = 0.0
    for ch in text:
        name = cmap.get(ord(ch))
        if not name:
            cursor += size * 0.3
            continue
        glyph = glyphset[name]
        glyph.draw(pen)
        advance = glyph.width * scale
        # SVGPathPen emits coordinates in font units; wrap in a transform.
        cursor += advance
    path = pen.getCommands()
    return (
        f'<path d="{path}" transform="translate({x:.2f} {y:.2f}) '
        f'scale({scale:.6f} {-scale:.6f}) translate({(cursor / scale - cursor):.4f} 0)" '
        f'fill="#FFFFFF"/>'
    )


# The pen above does not position individual glyphs, so build per-glyph with
# explicit advances (required for correct letter spacing).
def outlined_text(text: str, size: float, x: float, baseline: float, font: TTFont,
                  tracking: float = 0.0, fill: str = "#FFFFFF") -> str:
    cmap = font.getBestCmap()
    glyphset = font.getGlyphSet()
    upem = font["head"].unitsPerEm
    scale = size / upem
    parts = []
    cursor = 0.0
    for ch in text:
        name = cmap.get(ord(ch))
        if not name:
            cursor += size * 0.3
            continue
        glyph = glyphset[name]
        pen = SVGPathPen(glyphset)
        glyph.draw(pen)
        d = pen.getCommands()
        if d:
            parts.append(
                f'<path d="{d}" transform="translate({x + cursor:.2f} {baseline:.2f}) '
                f'scale({scale:.6f} {-scale:.6f})" fill="{fill}"/>'
            )
        cursor += glyph.width * scale + tracking
    return "\n  ".join(parts)


def main() -> None:
    font = TTFont(str(FONT))
    # Ayn mark: logo/gemini-svg.svg geometry (black tile, two white pills).
    mark = """  <g transform="translate(12 12) scale(0.9)">
    <rect width="256" height="256" rx="64" ry="64" fill="#000000"/>
    <rect x="76" y="88" width="38" height="80" rx="19" ry="19" fill="#FFFFFF"/>
    <rect x="142" y="88" width="38" height="80" rx="19" ry="19" fill="#FFFFFF"/>
  </g>"""
    ayn = outlined_text("Ayn", 96, 254, 124, font, tracking=2)
    sab = outlined_text("SABRWARE", 26, 256, 200, font, tracking=7, fill="#A3A3A3")
    svg = f"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 720 256" width="720" height="256" role="img" aria-label="Ayn by SabrWare">
  <title>Ayn — العين — SabrWare</title>
{mark}
  <!-- Outlined wordmarks; no live text, no font dependency -->
  {ayn}
  {sab}
</svg>
"""
    (HERE / "ayn-lockup.svg").write_text(svg, encoding="utf-8")
    print("wrote", HERE / "ayn-lockup.svg")


if __name__ == "__main__":
    main()
