# SPDX-License-Identifier: MIT
"""Draws casts (see.py) on a graphics card without a screen: skin, sun, soft shadow, a ground of square metres. A few hundred pictures a second. Needs moderngl; see.py draws on the processor without it."""
import moderngl
import numpy as np

VERTEX = """#version 330
uniform sampler2D bones; uniform mat4 view; uniform mat4 sun;
in vec3 P; in vec3 N; in vec4 J; in vec4 W; in vec3 C; out vec3 p, n, c; out vec4 s;
mat4 bone(float j){ int y=int(j+.5); return transpose(mat4(texelFetch(bones,ivec2(0,y),0),texelFetch(bones,ivec2(1,y),0),texelFetch(bones,ivec2(2,y),0),vec4(0,0,0,1))); }
void main(){ mat4 M=bone(J.x)*W.x+bone(J.y)*W.y+bone(J.z)*W.z+bone(J.w)*W.w; vec4 w=M*vec4(P,1); p=w.xyz; n=mat3(M)*N; c=C; s=sun*w; gl_Position=view*w; }"""
SHADE = """
uniform sampler2DShadow shade; uniform vec3 light; uniform vec3 eye; uniform vec3 sky;
float lit(vec4 s, float bias){ vec3 q=s.xyz/s.w*.5+.5; if(any(lessThan(q,vec3(0)))||any(greaterThan(q,vec3(1)))) return 1.; float a=0.; for(int x=-2;x<=2;x++) for(int y=-2;y<=2;y++) a+=texture(shade,vec3(q.xy+vec2(x,y)*1.3/4096.,q.z-bias)); return a/25.; }
vec3 tone(vec3 x){ x*=1.05; x=(x*(2.51*x+.03))/(x*(2.43*x+.59)+.14); return pow(clamp(x,0,1),vec3(1/2.2)); }
vec3 haze(vec3 c, float d){ return mix(c,sky,1.-exp(-pow(d/60.,2.))); }
"""
SKIN = "#version 330\n" + SHADE + """
in vec3 p,n,c; in vec4 s; out vec4 o;
void main(){ vec3 N=normalize(n); vec3 V=normalize(eye-p); if(!gl_FrontFacing) N=-N; float k=max(dot(N,light),0.)*lit(s,.0012); float low=clamp(p.y*.9+.35,0.,1.);
 vec3 amb=mix(vec3(.20,.18,.15),vec3(.42,.46,.52),N.y*.5+.5)*mix(.55,1.,low); vec3 a=c*(amb+vec3(1.75,1.62,1.42)*k); a+=pow(1.-max(dot(N,V),0.),4.)*.05; o=vec4(tone(haze(a,distance(eye,p))),1); }"""
PAINT_V = """#version 330
uniform sampler2D bones; uniform mat4 view; uniform mat4 sun;
in vec3 P; in vec3 N; in vec4 J; in vec4 W; in vec2 U; out vec3 p, n; out vec4 s; out vec2 q;
mat4 bone(float j){ int y=int(j+.5); return transpose(mat4(texelFetch(bones,ivec2(0,y),0),texelFetch(bones,ivec2(1,y),0),texelFetch(bones,ivec2(2,y),0),vec4(0,0,0,1))); }
void main(){ mat4 M=bone(J.x)*W.x+bone(J.y)*W.y+bone(J.z)*W.z+bone(J.w)*W.w; vec4 w=M*vec4(P,1); p=w.xyz; n=mat3(M)*N; q=U; s=sun*w; gl_Position=view*w; }"""
PAINT = "#version 330\n" + SHADE + """
uniform sampler2D albedo; uniform sampler2D bumps; uniform float hair; uniform float bumpy;
in vec3 p,n; in vec4 s; in vec2 q; out vec4 o;
void main(){ vec4 t=texture(albedo,q); float a=1.; if(hair>.5){ a=clamp((t.a-.35)/max(fwidth(t.a),.08)+.5,0.,1.); if(a<.05) discard; }
 vec3 N=normalize(n); if(hair<.5&&!gl_FrontFacing) N=-N; vec3 V=normalize(eye-p);
 vec3 x=dFdx(p), y=dFdy(p); vec2 u=dFdx(q), v=dFdy(q); vec3 T=x*v.y-y*u.y, B=y*u.x-x*v.x; float m=max(dot(T,T),dot(B,B));
 if(bumpy>.5&&m>0.){ vec3 b=texture(bumps,q).xyz*2.-1.; float k=inversesqrt(m); N=normalize(T*k*b.x-B*k*b.y+N*b.z); }
 float k=max((dot(N,light)+.15)/1.15,0.)*lit(s,.0022); vec3 amb=mix(vec3(.20,.18,.15),vec3(.42,.46,.52),N.y*.5+.5)*mix(.55,1.,clamp(p.y*.9+.35,0.,1.));
 vec3 c=pow(t.rgb,vec3(2.2))*.62*(amb+vec3(1.75,1.62,1.42)*k); c+=pow(1.-max(dot(N,V),0.),4.)*.04; o=vec4(tone(haze(c,distance(eye,p))),a); }"""
GROUND_V = "#version 330\nuniform mat4 view; uniform mat4 sun; uniform vec3 mid; in vec2 q; out vec3 p; out vec4 s; void main(){ p=vec3(q.x*150.+mid.x,0,q.y*150.+mid.z); s=sun*vec4(p,1); gl_Position=view*vec4(p,1); }"
GROUND = "#version 330\n" + SHADE + """
in vec3 p; in vec4 s; out vec4 o;
void main(){ vec2 w=max(fwidth(p.xz),1e-4)*1.2, f=p.xz; vec2 i=2.*(abs(fract((f-.5*w)*.5)-.5)-abs(fract((f+.5*w)*.5)-.5))/w; float k=clamp(.5-.5*i.x*i.y,0.,1.);
 vec3 c=mix(vec3(.21,.20,.15),vec3(.33,.31,.24),k); o=vec4(tone(haze(c*(vec3(.42,.44,.47)+vec3(1.5,1.4,1.2)*light.y*lit(s,.0004)),distance(eye,p))),1); }"""


def look(eye, at, wide, aspect, near=.1, far=400.0):
    """A camera `wide` degrees across -> matrix."""
    f = at - eye
    f /= np.linalg.norm(f)
    r = np.cross(f, [0, 1, 0])
    r /= np.linalg.norm(r)
    V = np.eye(4)
    V[:3, :3] = np.stack([r, np.cross(r, f), -f])
    V[:3, 3] = -V[:3, :3] @ eye
    t = 1 / np.tan(np.radians(wide) / 2)
    return np.array([[t, 0, 0, 0], [0, t * aspect, 0, 0], [0, 0, (far + near) / (near - far), 2 * far * near / (near - far)], [0, 0, -1, 0]]) @ V


def normals(P, F):
    U, one = np.unique(P.round(5), axis=0, return_inverse=True)
    f = one.ravel()[F]
    n = np.cross(U[f[:, 1]] - U[f[:, 0]], U[f[:, 2]] - U[f[:, 0]])
    N = np.zeros_like(U)
    for k in range(3):
        np.add.at(N, f[:, k], n)
    N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12)
    return N[one.ravel()]


class Stage:
    def __init__(self, cast, size, samples=8, stones=None):
        self.size, g = size, moderngl.create_context(standalone=True, backend="egl")
        self.g = g
        g.enable(moderngl.DEPTH_TEST)
        rows, at, tri = [], 0, []
        for P, F, J, W, colour in cast.parts:
            rows.append(np.hstack([P, normals(P, F), J, W, np.tile(colour, (len(P), 1))]))
            tri.append(F + at)
            at += len(P)
        if stones:                                                                      # what stands still: joint -1 is none, so it gets one of its own
            P, F = stones
            rows.append(np.hstack([P, normals(P, F), np.tile([len(cast.names), 0, 0, 0], (len(P), 1)), np.tile([1, 0, 0, 0], (len(P), 1)), np.tile((.30, .29, .27), (len(P), 1))]))
            tri.append(F + at)
        if not rows:                                                                   # nothing but the painted animal: one triangle without a size
            rows, tri = [np.zeros((3, 17), "f4")], [np.arange(3)[None]]
        self.painted = [self._paint(q) for q in getattr(cast, "painted", ())]
        v, i = g.buffer(np.vstack(rows).astype("f4").tobytes()), g.buffer(np.vstack(tri).astype("i4").tobytes())
        self.skin, self.dark, self.floor = g.program(VERTEX, SKIN), g.program(VERTEX, "#version 330\nvoid main(){}"), g.program(GROUND_V, GROUND)
        lay = "3f 3f 4f 4f 3f"
        self.body = g.vertex_array(self.skin, [(v, lay, "P", "N", "J", "W", "C")], i)
        self.cast = g.vertex_array(self.dark, [(v, "3f 12x 4f 4f 12x", "P", "J", "W")], i)
        self.skins = [(g.vertex_array(self.coat, [(b, "3f 3f 4f 4f 2f", "P", "N", "J", "W", "U")], f), None if hair else g.vertex_array(self.dark, [(b, "3f 12x 4f 4f 8x", "P", "J", "W")], f), pics, hair) for b, f, pics, hair in self.painted]
        self.ground = g.vertex_array(self.floor, [(g.buffer(np.array([-1, -1, 1, -1, -1, 1, 1, 1], "f4").tobytes()), "2f", "q")])
        self.joints = len(cast.names) + 1
        self.bones = g.texture((3, self.joints), 4, dtype="f4")
        self.bones.filter = moderngl.NEAREST, moderngl.NEAREST
        self.depth = g.depth_texture((4096, 4096))
        self.depth.compare_func = "<="
        self.shadow = g.framebuffer(depth_attachment=self.depth)
        self.many = g.framebuffer([g.renderbuffer(size, 4, samples=samples)], g.depth_renderbuffer(size, samples=samples))
        self.one = g.framebuffer([g.renderbuffer(size, 4)])

    def _paint(self, q):
        """A part with pictures: P, N, J, W, UV, F, albedo, bumps (or None), hair."""
        g = self.g
        if not hasattr(self, "coat"):
            self.coat = g.program(PAINT_V, PAINT)

        def tex(a):
            t = g.texture((a.shape[1], a.shape[0]), a.shape[2], a.tobytes(), alignment=1)
            t.build_mipmaps()
            t.anisotropy = 8.0
            return t
        rows = np.hstack([q["P"], q["N"], q["J"], q["W"], q["UV"]]).astype("f4")
        return g.buffer(rows.tobytes()), g.buffer(q["F"].astype("i4").tobytes()), (tex(q["albedo"]), tex(q["bumps"]) if q.get("bumps") is not None else None), q.get("hair", False)

    def picture(self, B, cam):
        """B [joint, 4, 4], cam: eye, at, degrees across, and how far round it is lit (0: as usual) -> pixels."""
        g, cam = self.g, np.asarray(cam, float)
        eye, at = cam[:3], cam[3:6]
        d = eye - at
        d[1] = 0
        d /= max(np.linalg.norm(d), 1e-9)
        light = np.array([0, .95, 0]) + .55 * d + .45 * np.array([d[2], 0, -d[0]])       # over the camera's right shoulder, as see.py has it
        light /= np.linalg.norm(light)
        span = cam[7] or 6.5                                                             # metres round the middle that throw a shadow
        mid = np.array([at[0], max(.8, at[1] - 1), at[2]])
        S = look(mid + light * 30, mid, 1, 1)
        R = S[:3, :3] * 0
        f = -light
        r = np.cross(f, [0, 1, 0])
        r /= np.linalg.norm(r)
        R = np.stack([r, np.cross(r, f), -f])
        sun = np.eye(4)
        sun[:3, :3] = R / np.array([[span], [span], [-2.2 * span]])
        sun[:3, 3] = -sun[:3, :3] @ mid
        view = look(eye, at, cam[6], self.size[0] / self.size[1])
        M = np.concatenate([np.asarray(B)[:, :3], np.eye(4)[None, :3]]).astype("f4")
        self.bones.write(M.tobytes())
        self.bones.use(0)
        self.shadow.use()
        self.shadow.clear(depth=1)
        self.dark["bones"], self.dark["view"] = 0, tuple(sun.T.ravel())
        self.cast.render()
        for _, dark, _, _ in self.skins:
            if dark:
                dark.render()
        self.many.use()
        sky = (.62, .67, .72)
        tone = lambda x: (np.clip((x * (2.51 * x + .03)) / (x * (2.43 * x + .59) + .14), 0, 1)) ** (1 / 2.2)
        self.many.clear(*tone(np.array(sky) * 1.05), 1, depth=1)
        self.depth.use(1)
        for p in (self.skin, self.floor, *([self.coat] if self.skins else [])):
            for k, x in dict(view=tuple(view.T.ravel()), sun=tuple(sun.T.ravel()), light=tuple(light), eye=tuple(eye), sky=sky, shade=1, bones=0, mid=tuple(mid)).items():
                if k in p:
                    p[k] = x
        self.ground.render(moderngl.TRIANGLE_STRIP)
        self.body.render()
        for body, _, (albedo, bumps), hair in self.skins:
            albedo.use(2)
            (bumps or albedo).use(3)
            self.coat["albedo"], self.coat["bumps"], self.coat["hair"], self.coat["bumpy"] = 2, 3, float(hair), float(bumps is not None)
            if hair:
                g.enable_direct(0x809E)                                                  # alpha to coverage: strips of hair without a hard edge
            body.render()
            if hair:
                g.disable_direct(0x809E)
        g.copy_framebuffer(self.one, self.many)
        return np.frombuffer(self.one.read(components=3, alignment=1), "u1").reshape(self.size[1], self.size[0], 3)[::-1]
