"""Generates the UVCMirror icons.

  app.ico      - the app (exe, shortcuts, taskbar, installer): a wireframe monitor, no badge
  app_idle.ico - tray, stopped:   red badge
  app_warn.ico - tray, starting:  orange badge
  app_run.ico  - tray, mirroring: green badge
plus icon_preview.png (the 256 px app icon, for docs/icon.png).

app.ico (from 2.0.0): a white outline monitor on a short stand, in the spirit of the taskbar's
network icon - rounded corners, round line ends, no antennas, no badge. A thin dark edge runs
round the white strokes so the outline still reads on a light background (the installer, a
light taskbar or desktop); on a dark one it disappears into it.

The settings window's sidebar logo (BrandMark in UI/Controls.cs) draws app.ico's monitor with
the same proportions, so the two match.

The tray mark: a white wireframe TV - screen outline, antennas and a stand bar - on a rounded-square
badge with a top-to-bottom gradient, in the style of Creative Stage Arc's icon. The badge colour
carries the mirroring state in the tray; the TV is always white.

Each size is drawn on its own rather than shrunk from 256 px: lengths are worked out in that
size's own pixels and snapped to the pixel grid, then drawn 16x larger and scaled down, so the
lines land on whole pixels and stay crisp at 16 px. The smallest sizes drop the antennas and
thicken the strokes, the way a hand-drawn small frame would.

Run: python make_icon.py   (needs Pillow)
"""
from PIL import Image, ImageDraw
import os

HERE = os.path.dirname(os.path.abspath(__file__))
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
SS = 16  # supersampling factor

# (top, bottom) of each badge's gradient. Red is the app's own colour; orange and green are the
# tray's starting and mirroring states. Bright tops, deeper bottoms, as in Stage ARC's badge.
RED    = ((246, 78, 78),  (196, 16, 28))
ORANGE = ((255, 158, 60), (240, 102, 0))
GREEN  = ((92, 206, 112), (22, 146, 70))
WHITE  = (255, 255, 255, 255)


def gradient(size, top, bottom):
    g = Image.new("RGBA", (size, size))
    px = g.load()
    for y in range(size):
        t = y / max(1, size - 1)
        c = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)) + (255,)
        for x in range(size):
            px[x, y] = c
    return g


def draw_icon(n, colours):
    """One frame, n x n pixels."""
    big = n * SS

    # -- badge: gradient clipped to a rounded square ------------------------
    mask = Image.new("L", (big, big), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, big - 1, big - 1), radius=round(n * 0.225) * SS, fill=255)
    img = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    img.paste(gradient(big, *colours), (0, 0), mask)

    d = ImageDraw.Draw(img)

    def px(v):
        """A length in this frame's own pixels, snapped to the grid, at supersampled scale."""
        return round(v) * SS

    small = n <= 24
    # Stroke: about 7.5% of the size, never under 2 px - one-pixel lines vanish into the badge.
    stroke = max(2, round(n * 0.075)) if not small else max(2, round(n * 0.11))

    # -- screen: a rounded outline, landscape -----------------------------------
    if small:
        sx0, sy0, sx1, sy1 = n * 0.16, n * 0.22, n * 0.84, n * 0.70
    else:
        sx0, sy0, sx1, sy1 = n * 0.19, n * 0.30, n * 0.81, n * 0.70
    box = (px(sx0), px(sy0), px(sx1) - 1, px(sy1) - 1)
    rad = max(SS, px(n * 0.075))
    d.rounded_rectangle(box, radius=rad, outline=WHITE, width=px(stroke))

    # -- antennas: a V above the screen (left out where they'd only be a smudge) --
    if not small:
        cx = px(n / 2)
        top_y = px(sy0) + px(stroke) // 2
        aw = max(2, round(n * 0.06)) * SS
        for tip in (px(n * 0.34), px(n * 0.66)):
            d.line((cx, top_y, tip, px(n * 0.10)), fill=WHITE, width=aw)
        # round ends
        r = aw // 2
        for tip in (px(n * 0.34), px(n * 0.66)):
            d.ellipse((tip - r, px(n * 0.10) - r, tip + r, px(n * 0.10) + r), fill=WHITE)

    # -- stand: a bar under the screen, like the bar under Stage ARC's speaker ----
    if small:
        bx0, by0, bx1, by1 = n * 0.30, n * 0.78, n * 0.70, n * 0.78 + stroke
    else:
        bh = max(2, round(n * 0.06))
        bx0, by0, bx1, by1 = n * 0.30, n * 0.78, n * 0.70, n * 0.78 + bh
    d.rounded_rectangle((px(bx0), px(by0), px(bx1) - 1, px(by1) - 1),
                        radius=(px(by1) - px(by0)) // 2, fill=WHITE)

    return img.resize((n, n), Image.LANCZOS)


def draw_monitor(n):
    """The app icon, n x n pixels: a wireframe monitor."""
    big = n * SS
    img = Image.new("RGBA", (big, big), (0, 0, 0, 0))

    def u(v):
        """A length in this frame's own pixels at supersampled scale (not snapped: the round
        corners and caps are smooth on purpose, and the supersampling keeps them clean)."""
        return int(round(v * SS))

    # Stroke about 1/12 of the size, with a floor that keeps 16 px lines a solid 1.5 px.
    stroke = max(1.5, n / 12.0)
    edge = max(1.0, n / 32.0)           # the dark contour round the white
    half = stroke / 2

    # Screen: landscape, rounded. Stand: a short neck and a foot with round ends.
    x0, y0 = n * 0.09 + half, n * 0.17 + half
    x1, y1 = n * 0.91 - half, n * 0.66 - half
    rad = n * 0.09
    neck_top = y1 + half
    foot_y = n * 0.84
    fx0, fx1 = n * 0.32, n * 0.68
    cx = n / 2

    def shape(d, colour, extra):
        w = u(stroke + 2 * extra)
        # PIL draws a rectangle's outline INWARD from the box; grow the box by half the width
        # so the stroke is centred on the outline, like the lines below.
        h = w // 2
        d.rounded_rectangle((u(x0) - h, u(y0) - h, u(x1) + h, u(y1) + h),
                            radius=u(rad) + h, outline=colour, width=w)
        d.line((u(cx), u(neck_top), u(cx), u(foot_y)), fill=colour, width=w)
        d.line((u(fx0), u(foot_y), u(fx1), u(foot_y)), fill=colour, width=w)
        r = w / 2
        for px_ in (fx0, fx1):                 # round ends on the foot
            c = u(px_)
            d.ellipse((c - r, u(foot_y) - r, c + r, u(foot_y) + r), fill=colour)

    # Dark contour first, then the white outline over it. The contour is drawn on its own layer
    # and composited, so where strokes overlap it does not pile up darker.
    halo = Image.new("RGBA", (big, big), (0, 0, 0, 0))
    shape(ImageDraw.Draw(halo), (28, 28, 32, 215), edge)
    img = Image.alpha_composite(img, halo)
    shape(ImageDraw.Draw(img), WHITE, 0)

    return img.resize((n, n), Image.LANCZOS)


def write_app_ico(path):
    frames = [draw_monitor(n) for n in SIZES]
    frames[-1].save(path, format="ICO", sizes=[(n, n) for n in SIZES], append_images=frames[:-1])


def write_ico(path, colours):
    frames = [draw_icon(n, colours) for n in SIZES]
    frames[-1].save(path, format="ICO", sizes=[(n, n) for n in SIZES], append_images=frames[:-1])


# The tray keeps the coloured badge: its colour is the mirroring state.
for name, colours in (("app_idle", RED), ("app_warn", ORANGE), ("app_run", GREEN)):
    write_ico(os.path.join(HERE, name + ".ico"), colours)

write_app_ico(os.path.join(HERE, "app.ico"))
draw_monitor(256).save(os.path.join(HERE, "icon_preview.png"))
print("wrote app.ico, app_idle.ico, app_warn.ico, app_run.ico, icon_preview.png")
