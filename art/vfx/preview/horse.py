"""The horse for the previews: the model posed by the anim lane's clips on the CPU, drawn into the preview stage with its textures."""
import ctypes
import json
import struct
from pathlib import Path

import numpy as np
from PIL import Image

REPO = Path(__file__).resolve().parents[3]
TYPES = {5126: ("f4", 4), 5122: ("i2", 2), 5123: ("u2", 2), 5121: ("u1", 1), 5125: ("u4", 4)}
WIDTH = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}
SLOTS = {"Head": "skull", "Pelvis": "spine_002", "Chest": "chest", "FootL": "f_hoof_L", "FootR": "f_hoof_R", "FootRL": "r_hoof_L",
         "FootRR": "r_hoof_R", "Generic00": "seat", "Generic01": "nose_L"}
MIRROR = np.diag([-1.0, 1.0, 1.0, 1.0])     # glTF's axes to the game's: x to the right, y up, z ahead


class File:
    def __init__(self, path):
        b = open(path, "rb").read()
        n, = struct.unpack_from("<I", b, 12)
        self.doc, self.blob = json.loads(b[20:20 + n]), b[28 + n:]

    def read(self, i):
        a = self.doc["accessors"][i]
        v = self.doc["bufferViews"][a["bufferView"]]
        t, s = TYPES[a["componentType"]]
        c = WIDTH[a["type"]]
        at, stride = v.get("byteOffset", 0) + a.get("byteOffset", 0), v.get("byteStride", s * c)
        raw = np.lib.stride_tricks.as_strided(np.frombuffer(self.blob, "u1", offset=at), (a["count"], s * c), (stride, 1))
        x = np.ascontiguousarray(raw).view(t).reshape(-1, c)
        return x / 32767 if t == "i2" else x        # the turns of a clip (art/anim/smaller.py)


def matrix(t, q, s):
    x, y, z, w = q
    m = np.eye(4)
    m[:3, :3] = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                          [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                          [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * np.asarray(s)
    m[:3, 3] = t
    return m


def quaternion(m):
    w = np.sqrt(max(0.0, 1 + m[0, 0] + m[1, 1] + m[2, 2])) / 2
    x = np.copysign(np.sqrt(max(0.0, 1 + m[0, 0] - m[1, 1] - m[2, 2])) / 2, m[2, 1] - m[1, 2])
    y = np.copysign(np.sqrt(max(0.0, 1 - m[0, 0] + m[1, 1] - m[2, 2])) / 2, m[0, 2] - m[2, 0])
    z = np.copysign(np.sqrt(max(0.0, 1 - m[0, 0] - m[1, 1] + m[2, 2])) / 2, m[1, 0] - m[0, 1])
    q = np.array([x, y, z, w])
    return tuple(q / np.linalg.norm(q))


class Clips:
    """Where every joint is at a time of a clip."""

    def __init__(self, path):
        f = File(path)
        self.nodes = f.doc["nodes"]
        self.name = {n.get("name"): i for i, n in enumerate(self.nodes)}
        self.parent = {c: i for i, n in enumerate(self.nodes) for c in n.get("children", [])}
        self.order = []
        roots = [i for i in range(len(self.nodes)) if i not in self.parent]
        while roots:
            i = roots.pop()
            self.order.append(i)
            roots += self.nodes[i].get("children", [])
        self.clips = {}
        for a in f.doc["animations"]:
            ch = {}
            for c in a["channels"]:
                s = a["samplers"][c["sampler"]]
                ch[(c["target"]["node"], c["target"]["path"])] = (f.read(s["input"])[:, 0].astype(float), f.read(s["output"]).astype(float))
            self.clips[a["name"]] = (ch, max(v[0][-1] for v in ch.values()))
        self.kept = {}

    def seconds(self, clip):
        return self.clips[clip][1]

    def pose(self, clip, t):
        """World matrices of all joints, by node, in glTF's axes."""
        key = (clip, round(t * 240))
        if key in self.kept:
            return self.kept[key]
        ch, _ = self.clips[clip]

        def at(i, path, rest):
            if (i, path) not in ch:
                return np.array(self.nodes[i].get(path, rest), float)
            T, V = ch[(i, path)]
            if len(T) == 1:
                return V[0]
            k = int(np.clip(np.searchsorted(T, t, side="right") - 1, 0, len(T) - 2))
            f = np.clip((t - T[k]) / (T[k + 1] - T[k]), 0, 1)
            a, b = V[k], V[k + 1]
            if path == "rotation":
                b = -b if a @ b < 0 else b
                r = a * (1 - f) + b * f
                return r / np.linalg.norm(r)
            return a * (1 - f) + b * f
        out = {}
        for i in self.order:
            m = matrix(at(i, "translation", (0, 0, 0)), at(i, "rotation", (0, 0, 0, 1)), at(i, "scale", (1, 1, 1)))
            out[i] = out[self.parent[i]] @ m if i in self.parent else m
        if len(self.kept) > 400:
            self.kept.clear()
        self.kept[key] = out
        return out

    def slot(self, clip, t, slot, where):
        """(position, rotation) of a slot in the game's axes; `where` is the horse's own matrix there."""
        m = where @ MIRROR @ self.pose(clip, t)[self.name[SLOTS[slot]]] @ MIRROR
        r = m[:3, :3] / np.linalg.norm(m[:3, :3], axis=0)
        return tuple(m[:3, 3]), quaternion(r)


class Mesh:
    """The skinned model: positions and normals for a pose, and its textures as small RGBA pictures."""

    def __init__(self, path, clips, size=512, livery="bay"):
        f = File(path)
        d = f.doc
        skin = d["skins"][0]
        names = [d["nodes"][j]["name"] for j in skin["joints"]]
        self.joints = [clips.name[n] for n in names]
        self.inverse = f.read(skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(np.float32)
        pos, nor, uv, jo, we, mat, idx, base = [], [], [], [], [], [], [], 0
        for p in d["meshes"][0]["primitives"]:
            a = p["attributes"]
            v = f.read(a["POSITION"]).astype(np.float32)
            pos.append(v)
            nor.append(f.read(a["NORMAL"]).astype(np.float32))
            uv.append(f.read(a["TEXCOORD_0"]).astype(np.float32))
            jo.append(f.read(a["JOINTS_0"]).astype(np.int32))
            w = f.read(a["WEIGHTS_0"]).astype(np.float32)
            we.append(w / np.maximum(w.sum(1, keepdims=True), 1e-6))
            mat.append(np.full(len(v), p["material"], np.float32))
            idx.append(f.read(p["indices"])[:, 0].astype(np.uint32) + base)
            base += len(v)
        self.pos, self.nor, self.uv, self.mat, self.index = map(np.concatenate, (pos, nor, uv, mat, idx))
        self.jo, self.we = np.concatenate(jo), np.concatenate(we)
        self.pictures = []
        looks = {k: v for b in REPO.glob("blocks/*.json") for k, v in json.loads(b.read_text()).get("materials", {}).items()}
        for m in d["materials"]:
            part = m["name"].removeprefix("WH_").lower()
            look = looks.get(f"warhorse.{part}.{livery}") or looks[f"warhorse.{part}"]
            tint = np.array([int(look.get("tint", "#ffffff")[i:i + 2], 16) / 255 for i in (1, 3, 5)], np.float32) ** 2.2
            if look.get("kind") == "metal":
                tint = tint * 0.45    # this preview has nothing for steel to mirror: a grey meadow, roughly
            im = Image.open(REPO / look["albedo"]).convert("RGBA").resize((size, size), Image.BOX)
            a = np.asarray(im, np.float32) / 255
            a = np.concatenate([a[..., :3] ** 2.2 * tint[:3], a[..., 3:]], -1)
            a[..., :3] **= 1 / 2.2
            self.pictures.append((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8).tobytes())
        self.size = size

    def posed(self, world, where):
        m = np.stack([(where @ MIRROR @ world[j]) for j in self.joints]).astype(np.float32) @ self.inverse
        rows = np.einsum("vk,vkij->vij", self.we, m[self.jo][:, :, :3, :], optimize=True)
        p = np.einsum("vij,vj->vi", rows[:, :, :3], self.pos) + rows[:, :, 3]
        n = np.einsum("vij,vj->vi", rows[:, :, :3], self.nor)
        return np.concatenate([p, n, self.uv, self.mat[:, None]], 1).astype(np.float32)


VS = """
layout(std430, set = 0, binding = 1) readonly buffer Mesh { float v[]; };
layout(location = 0) out vec3 world; layout(location = 1) out vec3 n; layout(location = 2) out vec2 uv; layout(location = 3) flat out int material;
void main() {
    int i = gl_VertexIndex * 9;
    world = vec3(v[i], v[i + 1], v[i + 2]); n = vec3(v[i + 3], v[i + 4], v[i + 5]); uv = vec2(v[i + 6], v[i + 7]); material = int(v[i + 8]);
#ifdef SHADOW
    world = vec3(world.xz - sun.xz / sun.y * max(world.y, 0.0), 0.012).xzy;
    uv = vec2(0);
#endif
    gl_Position = project(world);
}"""
FS = """
#extension GL_EXT_nonuniform_qualifier : require
layout(set = 0, binding = 2) uniform sampler smooth_;
layout(set = 0, binding = 3) uniform texture2D pictures[PICTURES];
layout(location = 0) in vec3 world; layout(location = 1) in vec3 n; layout(location = 2) in vec2 uv; layout(location = 3) flat in int material;
layout(location = 0) out vec4 color;
void main() {
#ifdef SHADOW
    color = vec4(0, 0, 0, 0.72 * sun.w / (sun.w + 0.35)); return;
#else
    vec4 t = texture(sampler2D(pictures[nonuniformEXT(material)], smooth_), fract(uv));
    if (t.a < 0.42) discard;
    vec3 a = pow(t.rgb, vec3(2.2)), m = normalize(n), eye_ = normalize(eye.xyz - world);
    if (dot(m, eye_) < 0.0) m = -m;
    float gloss = pow(max(dot(m, normalize(eye_ + sun.xyz)), 0.0), 40.0) * 0.12;
    vec3 c = a * (sunColor.rgb * sun.w * max(dot(m, sun.xyz) * 0.9 + 0.1, 0.0) + skyColor.rgb * (0.65 + 0.35 * m.y) + lights(world, m)) + gloss * sunColor.rgb * sun.w;
    color = vec4(haze(c, distance(world, eye.xyz)), 1);
#endif
}"""


class Drawn:
    """The horse on a stage: put() a pose, and the stage draws it and its shadow."""

    def __init__(self, stage, mesh):
        import tempfile

        import gpu
        import shaders
        import stage as st
        self.stage, self.mesh, g = stage, mesh, gpu.GPU
        self.layout = stage._layout((st.UNIFORM, 1, 0), (st.STORAGE, 1, 0), (st.SAMPLER, 1, st.IMMUTABLE), (st.IMAGE, len(mesh.pictures), 1))
        self.verts, self.index = st.Buf(len(mesh.pos) * 36), st.Buf(mesh.index.nbytes)
        self.index.put(mesh.index)
        stage.ubo.bind(self.layout, 0)
        self.verts.bind(self.layout, 1)
        for i, p in enumerate(mesh.pictures):
            stage._bind_image(self.layout, 3, stage._image(mesh.size, mesh.size, st.RGBA8, 4, 0, ctypes.c_char_p(p)), i)
        head = shaders.COMMON.replace("#version 460\n", f"#version 460\n#define PICTURES {len(mesh.pictures)}\n", 1)
        dark = head.replace("#version 460\n", "#version 460\n#define SHADOW\n", 1)
        with tempfile.TemporaryDirectory() as folder:
            self.solid = stage._pipeline(self.layout, head + VS, head + FS, folder, depth=st.D32F, compare=st.GREATER, write=True)
            self.shadow = stage._pipeline(self.layout, dark + VS, dark + FS, folder, blend=st.PREMULTIPLIED, depth=st.D32F, compare=st.GREATER, write=True)
        self.shown = True
        stage.extra = [self.draw]
        self.put = lambda world, where: self.verts.put(mesh.posed(world, where))

    def draw(self, lib):
        if self.shown:
            for p in (self.shadow, self.solid):
                lib.vg_cmd_draw_indexed(p, self.layout, self.index.id, len(self.mesh.index), 1)
