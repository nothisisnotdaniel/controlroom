# App icon

The home screen and browser tab icon (#206): a white dial ring, a ringed hub, a needle at about 1:30, four even
ticks and a glowing green arc on graphite. It replaced the flat blue dial.

## Files
- `design/app-icon-source.png`: the Gemini source image, 2048x2048 RGBA, sha256
  `0198e9aaa677726f829e6d658393563a7e965482db5ea98418871ca48cd264ba` (`IconTests.DesignSource` checks it). It shows
  the dial on a rounded graphite tile with a lighter rim, on a grey background (about 140) that is fully
  transparent in the alpha channel. It lives outside `wwwroot`, so it is never served or published.
- `design/make-icons.swift`: makes the three icons from the source. macOS only (CoreGraphics and ImageIO), run by
  hand, never by tests or CI.
- `src/ControlRoom.Server/wwwroot/icons/apple-touch-icon.png` (180 px), `icon-192.png` and `icon-512.png`: the
  script's output, 8-bit RGB PNGs (colour type 2, no alpha, not interlaced). `manifest.webmanifest` lists the 192
  and 512 px icons with `purpose: any`; `index.html` links the 180 px one as the Apple touch icon.

## The crop
The dial hub sits at (1024, 1024) in the source; the white ring's outer edge is 619 px from it. The tile's edges
are at about x 208..1840 and y 200..1844, and its rounded corner is about 712 px from the centre along the
diagonal. The script crops the square x 334, y 334, 1380x1380 (690 px each way from the hub): its corners stay
inside the tile's rounded corners and rim, so no transparent, grey or rim pixel is left, and the ring keeps a
graphite margin of about 71 px (5% of the crop) on every side. The crop is scaled with high-quality interpolation.
iOS's corner mask (about 22% radius) cuts only graphite.

`IconTests` checks the served icons pixel by pixel: the outer 2 px are dark graphite (each channel at most 90,
spread at most 24), no pixel is the old blue, the upper-right quarter has a green arc pixel, the centre is the white
hub, and on the centre line a white ring pixel lies between 5% and 25% of the width with graphite to its left.

## Remaking the icons
1. Replace `design/app-icon-source.png` if the design changed (and the sha256 in `IconTests.DesignSource`), and
   adjust the crop numbers in the script if the dial moved.
2. From `ControlRoom/`, run `swift design/make-icons.swift`.
3. The icons are shell files: raise `CacheVersion` in `wwwroot/room.js` and append `<version> <sha256>` to
   `tests/ControlRoom.Server.Tests/shell-cache.ledger` (`ShellCacheLedgerTests` prints the hash), and update the
   tests that pin the version. Without the bump an installed app keeps the old icon. iOS may also keep its own copy
   of the home screen icon until the app is removed and added to the home screen again.
