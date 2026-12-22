# Synthetic vehicle image test fixtures

All files are generated from two solid-color rectangles (1200 × 600 pixels). The portrait variants are 90-degree rotations (600 × 1200), and `small.png` is a 320 × 240 crop. They contain no photograph, personal data or third-party artwork. `orientation-gps.jpg` uses EXIF orientation 6 and fabricated zero-valued GPS coordinates. `oversized.png` declares 20,000 × 20,000 pixels in its header and has deliberately incomplete pixel data.

The PNG was generated from RGB scanlines using Python's standard zlib and struct modules. JPEG and WebP were encoded with libvips 8.15.1 at quality 90 and 85 respectively. HEIC was created in an isolated fixture generator using libvips 8.15.1 with the Ubuntu libheif x265 encoder plugin. The production container requires only the HEIC decoder. EXIF test fields were injected into a generated JPEG APP1 segment.

`portable.webp` is a metadata-free WebP rendition of `small.png` encoded with libwebp at quality 85. Its 320 × 240 dimensions permit use as both the full image and the thumbnail in profile exchange tests.
