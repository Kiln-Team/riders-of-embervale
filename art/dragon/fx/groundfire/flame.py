"""flame.py OUT NAME [key=value...] ... (several fires: NAME and its values, then -- and the next) : a low, wide ground fire simulated on the graphics card, seen from the side and a little from above.
Speed, a burning gas (r: 1 when it catches, 0 when it is used up), its heat T and its soot S are carried by the flow; buoyancy lifts it, the flow is made free of springs by one FFT. For each picture: how much the fire covers, its mean heat and how thick it is."""
import sys, math, time, torch, numpy as np
import torch.nn.functional as F
D = dict(seed=1, wide=4.8, deep=1.6, high=3.0, cells=384, frames=120, warm=60, sub=4, bed=3.3, spots=30, strong=5, lift=9.0, burn=1.9, cool=1.6, conf=.05, turb=.5, expand=1.6, tilt=.32, foot=.12, thick=7.0, size=1.0, gust=.35, drag=.15, push=1.0, low=.55, plump=1.0, fray=1.3, blur=2, mid=.8, taper=.3, gap=.20, tall=1.6, fine=.35)
dev = 'cuda'; torch.backends.cuda.matmul.allow_tf32 = True
def fire(out, name, P):
    t0 = time.time(); g = torch.Generator(device=dev).manual_seed(int(P['seed'])); rnd = np.random.default_rng(int(P['seed'])); h = P['wide'] / P['cells']; X, Y, Z = int(P['cells']), int(round(P['deep'] / h / 16) * 16), int(round(P['high'] / h / 16) * 16); dt = 1 / 24 / int(P['sub'])
    x = (torch.arange(X, device=dev) + .5) * h - P['wide'] / 2; y = (torch.arange(Y, device=dev) + .5) * h - Y * h / 2; z = (torch.arange(Z, device=dev) + .5) * h; zz, yy, xx = z[:, None, None], y[None, :, None], x[None, None, :]
    kx = 2 * math.pi * torch.fft.rfftfreq(X, h, device=dev); ky = 2 * math.pi * torch.fft.fftfreq(Y, h, device=dev); kz = 2 * math.pi * torch.fft.fftfreq(2 * Z, h, device=dev); kx[-1] = 0; ky[Y // 2] = 0; kz[Z] = 0
    KX, KY, KZ = kx[None, None, :], ky[None, :, None], kz[:, None, None]; K2 = KX ** 2 + KY ** 2 + KZ ** 2; K2[K2 == 0] = 1e9
    u = torch.zeros(3, Z, Y, X, device=dev); s = torch.zeros(3, Z, Y, X, device=dev)      # u: x y z; s: r T S
    edge = lambda a, half, w: torch.clamp((half - a.abs()) / w, 0, 1); calm = 1 - (1 - edge(xx, P['wide'] / 2, .35) * edge(yy, Y * h / 2, .18)) * .12; lid = torch.clamp((P['high'] - zz) / .5, 0, 1); low = 1 - P['drag'] * torch.exp(-zz / .06)
    base = torch.stack(torch.meshgrid(torch.arange(Z, device=dev, dtype=torch.float32), torch.arange(Y, device=dev, dtype=torch.float32), torch.arange(X, device=dev, dtype=torch.float32), indexing='ij'))[[2, 1, 0]]; dims = torch.tensor([X, Y, Z], device=dev, dtype=torch.float32)[:, None, None, None]
    def mirror(a, odd): return torch.cat([a, (-1 if odd else 1) * a.flip(0)], 0)
    def free(u, d):
        q = [torch.fft.rfftn(mirror(u[i], i == 2)) for i in range(3)]; w = 1j * (KX * q[0] + KY * q[1] + KZ * q[2]) - torch.fft.rfftn(mirror(d, False)); p = -w / K2
        return torch.stack([torch.fft.irfftn(q[i] - 1j * k * p, s=(2 * Z, Y, X))[:Z] for i, k in enumerate((KX, KY, KZ))])
    def look(a, at, mode='bilinear'): return F.grid_sample(a[None], ((at + .5) / dims * 2 - 1).permute(1, 2, 3, 0)[None], mode=mode, padding_mode='border', align_corners=False)[0]
    def carry(a, u):
        back = base - u * dt / h; back = base - look(u, (base + back) / 2) * dt / h; a1 = look(a, back); a0 = look(a1, 2 * base - back); c = a1 + .5 * (a - a0)
        hi = look(F.max_pool3d(a[None], 3, 1, 1)[0], back, 'nearest'); lo = look(-F.max_pool3d(-a[None], 3, 1, 1)[0], back, 'nearest'); return torch.minimum(torch.maximum(c, lo), hi)
    # the bed: small places that feed the fire, on an ellipse with a frayed edge; a few of them strong, each with a breath of its own
    spots = []
    for i in range(int(P['spots'])):
        for _ in range(80):
            r, t = math.sqrt(rnd.random()) * (P['mid'] if i < P['strong'] else 1), rnd.random() * 2 * math.pi; px, py = r * math.cos(t) * P['bed'] / 2, r * math.sin(t) * Y * h * .32
            if all((px - q[0]) ** 2 + 2.5 * (py - q[1]) ** 2 > P['gap'] ** 2 for q in spots): break
        big = i < P['strong']; spots.append((px, py, r, big, (rnd.uniform(.10, .16) if big else rnd.uniform(.04, .095)) * (1 - P['taper'] * r) * P['size'], *rnd.random(6)))
    def feed(t):
        m = torch.zeros(1, Y, X, device=dev); up = torch.zeros(1, Y, X, device=dev)
        for px, py, r, big, rad, a, b, c, d, e, f in spots:
            v = .55 + .38 * math.sin(6.28 * (a + t * (.35 + .5 * b))) + .28 * math.sin(6.28 * (c + t * (.9 + 1.1 * d))); v = max(0., min(1.15, v * (1.25 if big else 1.0)))
            cx = px + .07 * math.sin(6.28 * (e + t * .31 * (.6 + b))); cy = py + .05 * math.cos(6.28 * (f + t * .27 * (.6 + d))); q = torch.exp(-(((xx[0] - cx) / (rad * 1.35)) ** 2 + ((yy[0] - cy) / rad) ** 2) ** 1.5) * v; m[0] = torch.maximum(m[0], q); up[0] = torch.maximum(up[0], q * ((P['tall'] if big else P['fine']) * (1 - P['taper'] * r * r)))
        # the bed itself: small flames that wander over the whole of it
        a = F.grid_sample(wander, torch.stack(((xx[0] / P['wide'] * 2 + .13 * math.sin(t * .9)).expand(Y, X), (yy[0] / (Y * h) * 2 + .21 * math.sin(t * .7 + 2)).expand(Y, X), torch.full((Y, X), (t * .23) % 2 - 1, device=dev)), -1)[None, None], mode='bilinear', padding_mode='reflection', align_corners=False)[0, 0, 0]
        e = ((xx[0] / (P['bed'] / 2)) ** 2 + (yy[0] / (Y * h * .40)) ** 2).sqrt() + (rim - .5) * P['fray']; q = ((a - (1 - P['low'])) / .22).clamp(0, 1) * (1.05 - e).mul(3.5).clamp(0, 1) * .8; m[0] = torch.maximum(m[0], q); up[0] = torch.maximum(up[0], q * .3)
        return m, up
    rough = F.interpolate(torch.rand(1, 1, 8, 26, device=dev, generator=g), size=(Y, X), mode='bicubic', align_corners=False)[0, 0].clamp(0, 1); foot = P['foot'] * (.3 + 1.5 * rough); ease = ((zz - .25 * foot[None]) / foot[None]).clamp(0, 1); ease = ease * ease * (3 - 2 * ease)
    rim = F.interpolate(torch.rand(1, 1, 5, 13, device=dev, generator=g), size=(Y, X), mode='bicubic', align_corners=False)[0, 0]; wander = F.interpolate(torch.rand(1, 1, 14, 9, 24, device=dev, generator=g), scale_factor=4, mode='trilinear'); wander = (wander - wander.mean()) / wander.std() * .19 + .5
    N = int(P['warm'] + P['frames']); C, H, B = [], [], []; force = None; extra = int(P['tilt'] * Y)
    def see(s):
        T, S = s[1], s[2]; d_ = ((T - .10) / .30).clamp(0, 1) * (S * 2.2).clamp(0, 1) * ease * P['thick'] * h; seen, warm_, thr, tau = [torch.zeros(Z + extra, X, device=dev) for _ in range(4)]; thr[:] = 1
        for j in range(Y):
            o = int(P['tilt'] * j); q = thr[o:o + Z]; al = 1 - torch.exp(-d_[:, j]); w_ = q * al; seen[o:o + Z] += w_; warm_[o:o + Z] += w_ * T[:, j]; tau[o:o + Z] += d_[:, j]; thr[o:o + Z] = q * (1 - al)
        return seen.flip(0), (warm_ / seen.clamp(min=1e-5)).flip(0), tau.flip(0)
    for n in range(N):
        shots = []
        for k in range(int(P['sub'])):
            t = (n + k / P['sub']) / 24; m, up = feed(t)
            layer = torch.exp(-(zz / (.05 * P['plump'])) ** 2) * m; s[0] = torch.maximum(s[0], layer); s[2] = torch.maximum(s[2], layer); u[2] += layer * up * P['push'] * dt * 14
            r, T, S = s[0], s[1], s[2]; hot = (r > .02) * r; T = T + dt * 9.0 * hot * (1.25 - T).clamp(min=0); T = T - dt * P['cool'] * (T ** 3 * 1.3 + .35 * T) * (1 - .75 * hot); r = (r - dt * P['burn'] * (.55 + .45 * T)).clamp(min=0); S = S * (1 - dt * (.9 + 2.2 * (1 - hot)))
            s = torch.stack([r, T, S]) * torch.where(lid < 1, .5 + .5 * lid, torch.ones_like(lid)); u[2] += dt * P['lift'] * s[1]
            if P['conf']:
                w = torch.stack([torch.gradient(u[2], dim=1)[0] - torch.gradient(u[1], dim=0)[0], torch.gradient(u[0], dim=0)[0] - torch.gradient(u[2], dim=2)[0], torch.gradient(u[1], dim=2)[0] - torch.gradient(u[0], dim=1)[0]]) / h; a = w.norm(dim=0); G = torch.stack([torch.gradient(a, dim=2)[0], torch.gradient(a, dim=1)[0], torch.gradient(a, dim=0)[0]]); G = G / (G.norm(dim=0) + 1e-4)
                u = u + dt * P['conf'] * h * 60 * torch.linalg.cross(G, w, dim=0) * s[1].clamp(0, 1)
            if P['turb']:
                if force is None or (n * int(P['sub']) + k) % 6 == 0: last = force; new = torch.randn(1, 3, 12, 6, 18, device=dev, generator=g); force = new if force is None else .75 * force + .66 * new; push_ = F.interpolate(force, size=(Z, Y, X), mode='trilinear', align_corners=False)[0]
                u = u + dt * P['turb'] * push_
            u[0] += dt * P["gust"] * (math.sin(t * 1.9 + P["seed"] * 1.7) + .6 * math.sin(t * 4.3 + P["seed"])) * zz
            s = s * (1 - (1 - edge(xx, P['wide'] / 2 - .04, .22)) * .35); u = u * calm * (1 - .15 * (1 - lid)); u[:2] *= low; u = free(u, P['expand'] * 6 * hot * (1 - s[1]).clamp(0, 1)); s = carry(s, u); u = carry(u, u)
            if n >= P['warm'] and (int(P['sub']) - 1 - k) < P['blur']: shots.append(see(s))
        if n >= P['warm']: C.append(torch.stack([w[0] for w in shots]).mean(0).half().cpu()); H.append((torch.stack([w[0] * w[1] for w in shots]).sum(0) / torch.stack([w[0] for w in shots]).sum(0).clamp(min=1e-5)).half().cpu()); B.append(torch.stack([w[2] for w in shots]).mean(0).half().cpu())
    if not torch.isfinite(u).all(): print(name, 'BLEW UP', flush=True)
    C, H, B = [torch.stack(q).numpy() for q in (C, H, B)]; np.savez(f'{out}/{name}.npz', cover=C, heat=H, thick=B, cell=np.float32(h), par=str(P)); rows = np.where(C.max((0, 2)) > .3)[0]; tall = [(C.shape[1] - np.argmax(c.max(1) > .3)) * h for c in C[::12]]
    print(name, 'grid', (X, Y, Z), 'speed', round(float(u.norm(dim=0).max()), 2), 'heat p50/p99', np.percentile(H[C > .1], [50, 99]).round(2), 'tall m', np.round(tall, 2), round(time.time() - t0, 1), 's', flush=True)
def main():
    out, a = sys.argv[1], sys.argv[2:]; jobs = []; cur = []
    for w in a + ['--']:
        if w == '--': jobs.append(cur); cur = []
        else: cur.append(w)
    for j in jobs:
        if not j: continue
        P = dict(D)
        for w in j[1:]: k, v = w.split('='); assert k in P, k; P[k] = float(v)
        with torch.no_grad(): fire(out, j[0], P)
main()
