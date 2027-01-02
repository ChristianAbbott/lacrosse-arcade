"""Bake seamless combed grass data. Requires NumPy, SciPy and Pillow, offline only."""
from pathlib import Path
import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates
from PIL import Image

size = 512
rng = np.random.default_rng(18731)
z, x = np.indices((size, size), dtype=float)

def normalize(a):
    return (a - a.mean()) / a.std()

def field(radius):
    return normalize(gaussian_filter(rng.standard_normal(x.shape), radius, mode='wrap'))

# Integrate along a periodic flow field. Fine fibres and the wider tufts they
# grow in follow the same bends, avoiding independent salt-and-pepper glints.
angle = .45 + .49 * field(37) + .18 * field(12)
dx, dz = np.sin(angle), np.cos(angle)
def brush(radius, length):
    seed = field(radius)
    acc = seed.copy()
    for direction in (-1, 1):
        u, v = x.copy(), z.copy()
        for i in range(1, length + 1):
            def read(a):
                return map_coordinates(a, [v, u], order=1, mode='grid-wrap')
            du, dv = read(dx), read(dz)
            u += direction * du
            v += direction * dv
            acc += read(seed) * (.5 + .5 * np.cos(i * np.pi / (length + 1)))
    return normalize(acc)

channels = [brush(.94, 7), brush(2.75, 16), brush(10, 32)]
packed = np.rint(np.clip(128 + 49 * np.stack(channels, axis=2), 0, 255)).astype('uint8')
Image.fromarray(packed).save(Path(__file__).resolve().parents[1] / 'Resources/Art/WoodlandNap.png')
