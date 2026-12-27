# SPDX-License-Identifier: MIT
"""A little shorthand for Blender's shader nodes: what the film's paint (art/kit/film/beasts*.py) is written with."""
import bpy


class Net:
    def __init__(self, nt):
        self.nt, self.N, self.L = nt, nt.nodes.new, nt.links.new

    def put(self, sock, v):
        if v is None:
            return
        if isinstance(v, bpy.types.NodeSocket):
            self.L(v, sock)
        else:
            sock.default_value = (*v, 1) if hasattr(v, "__len__") and len(v) == 3 and sock.type == "RGBA" else v

    def math(self, op, a, b=None, c=None, clamp=False):
        n = self.N("ShaderNodeMath")
        n.operation, n.use_clamp = op, clamp
        for s, v in zip(n.inputs, (a, b, c)):
            self.put(s, v)
        return n.outputs[0]

    def vec(self, op, a, b=None, scale=None):
        n = self.N("ShaderNodeVectorMath")
        n.operation = op
        self.put(n.inputs[0], a), self.put(n.inputs[1], b)
        if scale is not None:
            self.put(n.inputs["Scale"], scale)
        return n.outputs["Value" if op in ("LENGTH", "DOT_PRODUCT", "DISTANCE") else "Vector"]

    def shade(self, f, a, b):
        """Two whole surfaces, mixed: what the film's leaves are, that let light through."""
        n = self.N("ShaderNodeMixShader")
        self.put(n.inputs[0], f)
        self.L(a, n.inputs[1])
        self.L(b, n.inputs[2])
        return n.outputs[0]

    def mix(self, f, a, b, how="MIX"):
        n = self.N("ShaderNodeMix")
        n.data_type, n.blend_type = "RGBA", how
        c = [i for i in n.inputs if i.type == "RGBA"]
        self.put(n.inputs[0], f), self.put(c[0], a), self.put(c[1], b)
        return [o for o in n.outputs if o.type == "RGBA"][0]

    def step(self, v, a, b, c=0., d=1.):
        n = self.N("ShaderNodeMapRange")
        n.interpolation_type = "SMOOTHSTEP"
        for s, x in zip(n.inputs, (v, a, b, c, d)):
            self.put(s, x)
        return n.outputs[0]

    def xyz(self, v):
        n = self.N("ShaderNodeSeparateXYZ")
        self.L(v, n.inputs[0])
        return n.outputs

    def noise(self, v, scale, detail=2.):
        n = self.N("ShaderNodeTexNoise")
        self.put(n.inputs["Vector"], v)
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value = scale, detail
        return n.outputs[0]
