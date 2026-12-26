"""Bake neutral heads and additive OpenXR displacements in Unity coordinates.
Source: Google GNM Shape v4 OpenXR Head, Apache-2.0. No pickle or full TF stack.
"""
from pathlib import Path
import hashlib
import struct
import numpy as np

root = Path(__file__).resolve().parents[1]
source = root / 'Models/gnm_openxr_head.npz'
if hashlib.sha256(source.read_bytes()).hexdigest() != '92b12b276fa9612c529ff58ff68847691ba31ec3551f498f8f7e32a5dc544229':
    raise ValueError('Expected Google OpenXR Head v4.0')
a = np.load(source, allow_pickle=False)
base = a['template_vertex_positions']
basis = a['vertex_identity_basis']
expr = a['expression_basis']
groups = dict(zip(a['vertex_group_names'], a['vertex_groups'] > .5))
# Outer corneas need a transparent material. Retain the inner sclera, iris and pupil.
faces = a['triangles']
faces = faces[~groups['eye_exteriors'][faces].any(1), ::-1].copy()
mirror = np.array([1,1,-1],np.float32)
out = root / 'UnityProject/Assets/HotFix/BusinessLogic/DigitalHuman/Editor/Heads.bin'
identities = [[1.4,-1.2,.3,1.1,-1.6],[-1.9,1.5,-1,-1.3,1.7],[.1,1.8,2.2,.2,-.9]]
tones = ['d8e0eb','b57757','657498']
eyes = ['269c8a','ac7438','4483a2']
def rgb(code):
    return list(bytes.fromhex(code))
with out.open('wb') as f:
    f.write(struct.pack('<4i',len(base), faces.size, len(identities), len(expr)))
    faces.astype('<i4').tofile(f)
    for k,params in enumerate(identities):
        weights = np.random.default_rng(380+k).normal(0,.58,len(basis)).astype('f')
        weights[:len(params)] = params
        pts = base + np.einsum('i,ijk->jk',weights,basis)
        # Frost's chin retracts behind the front gums at high lip_corner_puller weights.
        # Set both dental arches back together in rest space to preserve the bite.
        if k == 0:
            pts[groups['teeth'] | groups['gums'], 2] -= .0045
        (pts*mirror).astype('<f4').tofile(f)
        c = np.full((len(pts),4),255,np.uint8)
        c[:,:3]=rgb(tones[k])
        for name,col in [('eye_sockets','312d3a'),('scleras','c4ced6'),('irises',eyes[k]),('pupils','051326'),('mouth_sock','240f1e'),('tongue','9b4259'),('gums','7e3947'),('teeth','fff2d9')]:
            c[groups[name],:3] = rgb(col)
        c[groups['irises'] & ~groups['pupils'],3]=40
        c[groups['upper_lip']|groups['lower_lip'],:3] = rgb(['956d77','7d383e','453c5c'][k])
        x,y,z = base.T


        # Rest-space coordinates for smooth brows that follow facial deformations.
        uv = base[:,:2].copy()
        uv[z < .085] = 0
        uv.astype('<f4').tofile(f)
        c.tofile(f)
        print(k, pts.min(0),pts.max(0))
    for name,delta in zip(a['expression_names'],expr):
        f.write(name.encode().ljust(32,b'\0'))
        # Remove sub-5-micron residuals for Unity's sparse blendshape storage.
        delta[np.linalg.norm(delta,axis=1)<5e-6]=0
        (delta*mirror).astype('<f4').tofile(f)
print(out, out.stat().st_size, 'bytes',len(faces),'triangles')


