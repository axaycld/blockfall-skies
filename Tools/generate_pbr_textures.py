"""
Generates crisp, tileable 512x512 PBR textures (Normal, Smoothness, Albedo, Alpha)
directly into BlockfallSkies/Assets/Resources/Textures/ using Blender 5.3's bundled Python + NumPy.
Zero paid tools, 100% reproducible.
"""
import os
import math
import numpy as np
import bpy

OUT_DIR = r"D:\voxel+ace+combat\BlockfallSkies\Assets\Resources\Textures"
os.makedirs(OUT_DIR, exist_ok=True)


def save_rgba_png(name: str, rgba: np.ndarray):
    h, w, _ = rgba.shape
    img = bpy.data.images.new(name, width=w, height=h, alpha=True)
    # Blender expects flat float32 array bottom-to-top
    flat = np.clip(rgba, 0.0, 1.0).astype(np.float32).ravel()
    img.pixels.foreach_set(flat)
    img.filepath_raw = os.path.join(OUT_DIR, name)
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)
    print(f"[Texture] Saved {name} ({w}x{h})")


def height_to_normal(height: np.ndarray, strength: float = 2.5) -> np.ndarray:
    # Tileable central differences -> tangent-space normal map (RGB in 0..1)
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * strength
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * strength
    nx = -dx
    ny = -dy
    nz = np.ones_like(height)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    rgba = np.ones((height.shape[0], height.shape[1], 4), dtype=np.float32)
    rgba[..., 0] = (nx * inv_len) * 0.5 + 0.5
    rgba[..., 1] = (ny * inv_len) * 0.5 + 0.5
    rgba[..., 2] = (nz * inv_len) * 0.5 + 0.5
    return rgba


def tileable_fbm(size: int, base_freq: int = 4, octaves: int = 4, seed: int = 42) -> np.ndarray:
    rng = np.random.default_rng(seed)
    acc = np.zeros((size, size), dtype=np.float32)
    amp = 0.5
    freq = base_freq
    for _ in range(octaves):
        grid = rng.random((freq, freq), dtype=np.float32)
        y = np.linspace(0, freq, size, endpoint=False)
        x = np.linspace(0, freq, size, endpoint=False)
        yi = np.floor(y).astype(np.int32) % freq
        xi = np.floor(x).astype(np.int32) % freq
        yi1 = (yi + 1) % freq
        xi1 = (xi + 1) % freq
        yf = (y - np.floor(y))[:, None]
        xf = (x - np.floor(x))[None, :]
        # Smoothstep interpolation
        uy = yf * yf * (3.0 - 2.0 * yf)
        ux = xf * xf * (3.0 - 2.0 * xf)
        v00 = grid[yi[:, None], xi[None, :]]
        v10 = grid[yi[:, None], xi1[None, :]]
        v01 = grid[yi1[:, None], xi[None, :]]
        v11 = grid[yi1[:, None], xi1[None, :]]
        interp = (v00 * (1 - ux) + v10 * ux) * (1 - uy) + (v01 * (1 - ux) + v11 * ux) * uy
        acc += interp * amp
        amp *= 0.5
        freq *= 2
    acc = (acc - acc.min()) / (acc.max() - acc.min() + 1e-6)
    return acc


def generate_riveted_metal():
    """Ref Image 2 signature brushed riveted armor plate normal & smoothness maps (per voxel face UV 0..1)."""
    N = 512
    u = np.linspace(0.0, 1.0, N, endpoint=False)[None, :]
    v = np.linspace(0.0, 1.0, N, endpoint=False)[:, None]

    # Chamfered bevel border around each voxel face (0..1 UV)
    edge = np.minimum(np.minimum(u, 1.0 - u), np.minimum(v, 1.0 - v))
    bevel = np.clip(edge / 0.065, 0.0, 1.0)
    bevel = bevel * bevel * (3.0 - 2.0 * bevel)

    # Fine directional brushed metal micro-grain + subtle panel scratches
    fbm = tileable_fbm(N, 8, 5, seed=101)
    brush = tileable_fbm(N, 32, 3, seed=202) * 0.35 + fbm * 0.65

    # 4 recessed corner bolt/rivet bumps (matching Patchwork Fighter close-up in Ref Image 2!)
    rivet_h = np.zeros((N, N), dtype=np.float32)
    for rx, ry in [(0.13, 0.13), (0.87, 0.13), (0.13, 0.87), (0.87, 0.87)]:
        d = np.sqrt((u - rx) ** 2 + (v - ry) ** 2)
        # Subtle recessed ring + raised rivet head
        rivet_h += np.clip(1.0 - d / 0.036, 0.0, 1.0) * 0.55 - np.clip(1.0 - np.abs(d - 0.044) / 0.012, 0.0, 1.0) * 0.30

    height = bevel * 0.72 + brush * 0.12 + rivet_h * 0.25
    save_rgba_png("VoxelMetal_Normal.png", height_to_normal(height, strength=4.2))

    # Smoothness/AO mask: R = Smoothness (higher on brushed steel center, worn at edges), G = Detail AO
    smooth = np.clip(0.42 + brush * 0.32 + (1.0 - bevel) * 0.15, 0.0, 1.0)
    ao = np.clip(0.62 + bevel * 0.38 - np.maximum(0.0, -rivet_h) * 0.5, 0.0, 1.0)
    mask = np.ones((N, N, 4), dtype=np.float32)
    mask[..., 0] = smooth
    mask[..., 1] = ao
    mask[..., 2] = np.clip(0.35 + brush * 0.45, 0.0, 1.0)
    save_rgba_png("VoxelMetal_Mask.png", mask)


def generate_concrete_masonry():
    """Ref Image 1 architectural concrete/stone voxel normal & mask maps."""
    N = 512
    u = np.linspace(0.0, 1.0, N, endpoint=False)[None, :]
    v = np.linspace(0.0, 1.0, N, endpoint=False)[:, None]

    edge = np.minimum(np.minimum(u, 1.0 - u), np.minimum(v, 1.0 - v))
    bevel = np.clip(edge / 0.055, 0.0, 1.0)
    bevel = bevel * bevel * (3.0 - 2.0 * bevel)

    grain = tileable_fbm(N, 12, 5, seed=303)
    fine = tileable_fbm(N, 48, 3, seed=404)
    height = bevel * 0.65 + grain * 0.22 + fine * 0.13
    save_rgba_png("VoxelConcrete_Normal.png", height_to_normal(height, strength=3.4))

    mask = np.ones((N, N, 4), dtype=np.float32)
    mask[..., 0] = np.clip(0.18 + grain * 0.22, 0.0, 1.0)  # Matte stone roughness
    mask[..., 1] = np.clip(0.68 + bevel * 0.32, 0.0, 1.0)  # Crisp seam AO
    mask[..., 2] = np.clip(0.85 + grain * 0.15, 0.0, 1.0)
    save_rgba_png("VoxelConcrete_Mask.png", mask)


def generate_wet_asphalt():
    """Reflective wet night asphalt for Valmora streets & Runway 01 (captures moonlight & neon reflections!)."""
    N = 512
    puddle = tileable_fbm(N, 4, 4, seed=505)
    agg = tileable_fbm(N, 32, 4, seed=606)

    # Dark wet tarmac albedo
    albedo = np.ones((N, N, 4), dtype=np.float32)
    base = 0.075 + agg * 0.055 - np.clip((puddle - 0.52) * 0.12, 0.0, 0.04)
    albedo[..., 0] = base * 0.92
    albedo[..., 1] = base * 0.98
    albedo[..., 2] = base * 1.15
    save_rgba_png("WetAsphalt_Albedo.png", albedo)

    # Puddles are mirror-smooth (flat normal), dry aggregate is bumpy
    puddle_mask = np.clip((puddle - 0.48) * 3.8, 0.0, 1.0)
    h = agg * (1.0 - puddle_mask * 0.85)
    save_rgba_png("WetAsphalt_Normal.png", height_to_normal(h, strength=2.2))

    # Smoothness in alpha channel (URP Lit Metallic/Smoothness convention!)
    ms = np.zeros((N, N, 4), dtype=np.float32)
    ms[..., 0] = 0.08  # Low metallic
    ms[..., 3] = np.clip(0.28 + puddle_mask * 0.62, 0.0, 0.94)  # Glossy wet puddles!
    save_rgba_png("WetAsphalt_Mask.png", ms)


def generate_storm_cloud_and_halo():
    """Painterly billowing volumetric storm cloud sprite (Ref Images 2 & 3) + soft radial light halo."""
    N = 512
    y, x = np.mgrid[0:N, 0:N].astype(np.float32) / N
    cx = (x - 0.5) * 2.0
    cy = (y - 0.5) * 2.0

    # Multi-lobe billowy cumulus cloud silhouette
    lobes = [
        (0.0,  -0.05, 0.62, 0.46),
        (-0.38, -0.14, 0.46, 0.36),
        ( 0.40, -0.12, 0.48, 0.38),
        (-0.18,  0.22, 0.44, 0.34),
        ( 0.22,  0.18, 0.42, 0.32),
    ]
    shape = np.zeros((N, N), dtype=np.float32)
    for lx, ly, rx, ry in lobes:
        d = np.sqrt(((cx - lx) / rx) ** 2 + ((cy - ly) / ry) ** 2)
        shape = np.maximum(shape, np.clip(1.0 - d, 0.0, 1.0))

    fbm = tileable_fbm(N, 6, 5, seed=707)
    alpha = np.clip((shape * 1.15 - (1.0 - fbm) * 0.42) * 1.45, 0.0, 1.0)
    alpha = alpha * alpha * (3.0 - 2.0 * alpha)

    # Top rim catches cool backlit storm light, underside is deep moody charcoal-indigo
    top_light = np.clip((cy + 0.65) * 0.72 + fbm * 0.35, 0.0, 1.0)
    cloud = np.zeros((N, N, 4), dtype=np.float32)
    cloud[..., 0] = 0.07 + top_light * 0.22
    cloud[..., 1] = 0.11 + top_light * 0.30
    cloud[..., 2] = 0.19 + top_light * 0.44
    cloud[..., 3] = alpha
    save_rgba_png("StormCloud_Alpha.png", cloud)

    # Soft radial volumetric glow halo (for plasma cores, streetlights & ring bloom)
    r = np.sqrt(cx * cx + cy * cy)
    glow = np.exp(-r * r * 5.5) * np.clip(1.0 - r, 0.0, 1.0)
    halo = np.ones((N, N, 4), dtype=np.float32)
    halo[..., 3] = glow
    save_rgba_png("GlowHalo_Alpha.png", halo)


if __name__ == "__main__":
    generate_riveted_metal()
    generate_concrete_masonry()
    generate_wet_asphalt()
    generate_storm_cloud_and_halo()
    print("[Texture] All studio PBR textures generated cleanly!")
