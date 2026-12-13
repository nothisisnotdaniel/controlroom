// Makes the three PWA icons from design/app-icon-source.png (story #206, docs/app-icon.md).
// macOS only (CoreGraphics and ImageIO). Run by hand from ControlRoom/: swift design/make-icons.swift
// Never run by tests or CI; it reads and writes only the fixed paths below.
import CoreGraphics
import Foundation
import ImageIO
import UniformTypeIdentifiers

// The source is 2048x2048: a rounded graphite tile (edges at about x 208..1840, y 200..1844, corner at
// about 712 px from the centre along the diagonal) with the dial hub at (1024, 1024) and the white ring's
// outer edge 619 px from it. The crop is a 1380 px square centred on the hub (690 px each way from it):
// its corners stay inside the tile's rounded corners and lighter rim, and it keeps a graphite margin of
// about 71 px (5% of the crop) around the ring.
let sourcePath = "design/app-icon-source.png"
let cropX = 334
let cropY = 334
let cropSize = 1380
let outputs: [(path: String, size: Int)] = [
    ("src/ControlRoom.Server/wwwroot/icons/apple-touch-icon.png", 180),
    ("src/ControlRoom.Server/wwwroot/icons/icon-192.png", 192),
    ("src/ControlRoom.Server/wwwroot/icons/icon-512.png", 512),
]

func fail(_ message: String) -> Never {
    FileHandle.standardError.write((message + "\n").data(using: .utf8)!)
    exit(1)
}

guard let source = CGImageSourceCreateWithURL(URL(fileURLWithPath: sourcePath) as CFURL, nil),
      let image = CGImageSourceCreateImageAtIndex(source, 0, nil) else {
    fail("cannot read \(sourcePath); run from ControlRoom/")
}
guard image.width == 2048, image.height == 2048 else {
    fail("\(sourcePath) is not 2048x2048")
}
guard let crop = image.cropping(to: CGRect(x: cropX, y: cropY, width: cropSize, height: cropSize)) else {
    fail("cannot crop \(sourcePath)")
}
guard let space = CGColorSpace(name: CGColorSpace.sRGB) else {
    fail("no sRGB colour space")
}

for output in outputs {
    // No alpha channel: the PNG is written as 8-bit RGB (colour type 2), not interlaced.
    guard let context = CGContext(
        data: nil, width: output.size, height: output.size, bitsPerComponent: 8, bytesPerRow: 0,
        space: space, bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue) else {
        fail("cannot make a \(output.size) px context")
    }
    context.interpolationQuality = .high
    context.draw(crop, in: CGRect(x: 0, y: 0, width: output.size, height: output.size))
    guard let scaled = context.makeImage(),
          let destination = CGImageDestinationCreateWithURL(
              URL(fileURLWithPath: output.path) as CFURL, UTType.png.identifier as CFString, 1, nil) else {
        fail("cannot write \(output.path)")
    }
    CGImageDestinationAddImage(destination, scaled, nil)
    guard CGImageDestinationFinalize(destination) else {
        fail("cannot write \(output.path)")
    }
    print("wrote \(output.path) (\(output.size) px)")
}
