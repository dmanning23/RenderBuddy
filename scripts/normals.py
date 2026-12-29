"""Shape-based normal map for flat-colour sprite parts.
setup: pip install -r requirements.txt
usage: python normals.py diffuse.png [normal.png] [--gl]   (default: green down / Y flipped)
If no output is given, saves next to the source: Foo.png or Foo_Diffuse.png -> Foo_Normal.png"""
import argparse
from pathlib import Path
import numpy as np
from PIL import Image
from scipy import ndimage as nd
from scipy.sparse import coo_matrix
from scipy.sparse.linalg import spsolve
VOLUME, REGION = 0.5, 0.45   # whole-part roundness, per-colour bulge

def dome(mask):
    """Solve lap(u)=-4, u=0 outside. sqrt(u) is a hemisphere for a disc. Returns slopes x, y(down)."""
    m = np.pad(mask, 1); idx = -np.ones(m.shape, int); n = m.sum(); idx[m] = np.arange(n)
    y, x = np.nonzero(m); r, c = [np.arange(n)], [np.arange(n)]; v = [np.full(n, 4.)]
    for dy, dx in ((0,1),(0,-1),(1,0),(-1,0)):
        j = idx[y+dy, x+dx]; k = j >= 0
        r.append(np.arange(n)[k]); c.append(j[k]); v.append(-np.ones(k.sum()))
    u = np.zeros(m.shape)
    u[m] = spsolve(coo_matrix((np.concatenate(v), (np.concatenate(r), np.concatenate(c)))).tocsc(), np.full(n, 4.))
    gy, gx = np.gradient(u); h = np.sqrt(np.maximum(u, 1e-6))
    return tuple(np.where(m, np.clip(-g/(2*h), -3, 3), 0)[1:-1, 1:-1] for g in (gx, gy))

def build(rgba, y_down=True):
    solid = rgba[..., 3] > 127; X = np.zeros(solid.shape); Y = X.copy()
    def add(mask, s):
        lab, _ = nd.label(mask)
        for i, sl in enumerate(nd.find_objects(lab)):
            gx, gy = dome(lab[sl] == i+1); X[sl] += s*gx; Y[sl] += s*gy
    add(solid, VOLUME)
    for col in np.unique(rgba[solid][:, :3], axis=0):
        add(solid & (rgba[..., :3] == col).all(-1), REGION)
    N = np.dstack([X, Y if y_down else -Y, np.ones_like(X)]); N /= np.linalg.norm(N, axis=-1, keepdims=True)
    return np.clip(np.floor(N*127.5+128), 0, 255).astype(np.uint8), solid

def default_output(source):
    return source.with_name(source.stem.removesuffix('_Diffuse') + '_Normal' + source.suffix)

if __name__ == '__main__':
    p = argparse.ArgumentParser(description='Shape-based normal map for flat-colour sprite parts.')
    p.add_argument('source', type=Path, help='diffuse image')
    p.add_argument('target', type=Path, nargs='?',
                   help='output image (default: next to the source, with _Diffuse replaced by _Normal, or _Normal appended)')
    p.add_argument('--gl', action='store_true', help='OpenGL style, green up (default: green down)')
    args = p.parse_args()
    target = args.target or default_output(args.source)
    a = np.array(Image.open(args.source).convert('RGBA'))
    Image.fromarray(build(a, not args.gl)[0]).save(target)
    print(f'Saved {target}')
