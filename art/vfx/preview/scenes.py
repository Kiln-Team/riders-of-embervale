"""What the previews show: which clip plays when, how the horse moves, and which effects start: the clips' own events as assets/cook.json
has them, plus the ones C# plays."""
import json
import uuid
from pathlib import Path

REPO = Path(__file__).resolve().parents[3]
KILN = uuid.UUID("6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77")


def clip_events(clip):
    """[(seconds, effect, slot, attach)] of one pass of a clip."""
    looks = {str(uuid.uuid5(KILN, f"kiln-warhorse:vfx:{n}")): n for n in json.loads((REPO / "blocks/vfx.json").read_text())["vfx"]}
    steps = json.loads((REPO / "assets/cook.json").read_text())["steps"]
    clips = {n.split(".")[1]: c for s in steps if s["op"] == "clips" for n, c in s["clips"].items() if "." in n}
    return sorted((e["at"], looks[e["vfx"]], e["slot"], e.get("attach", True)) for e in clips[clip].get("events", []) if "vfx" in e)


# name: clip, passes, speed in m/s (or [[time, speed], ...]), stills in seconds, first second filmed
GAITS = {
    "walk": dict(clip="walk", seconds=6.0, speed=2.4, first=2.0),
    "trot": dict(clip="trot", seconds=4.4, speed=4.6, first=1.47),
    "canter": dict(clip="canter", seconds=4.0, speed=7.5, first=1.34),
    "gallop": dict(clip="gallop", seconds=4.0, speed=12.0, first=1.6),
}
ONCE = {
    "stop": dict(clip="stop", seconds=2.4, speed=[[0, 7.5], [0.3, 5.2], [0.75, 0.9], [1.0, 0]], lead="canter", stills=[0.15, 0.3, 0.5, 0.8, 1.2, 1.8]),
    "land": dict(clip="land", seconds=2.0, speed=0, stills=[0.08, 0.16, 0.3, 0.5, 0.9, 1.4]),
    "jump": dict(clip="jump", seconds=0.7, speed=9.0, lead="canter", stills=[0.06, 0.16, 0.28, 0.4, 0.52, 0.66]),
    "land_run": dict(clip="land_run", seconds=1.6, speed=9.0, stills=[0.06, 0.16, 0.28, 0.5, 0.8, 1.2]),
    "rise": dict(clip="rise", seconds=3.4, speed=0, stills=[1.1, 1.35, 1.6, 2.4, 2.6, 2.8]),
    "rear": dict(clip="rear", seconds=3.4, speed=0, stills=[0.6, 1.2, 1.53, 1.65, 1.95, 2.6]),
    "kick": dict(clip="kick", seconds=2.2, speed=0, stills=[0.32, 0.45, 0.55, 0.7, 1.0, 1.5]),
    "death": dict(clip="death", seconds=4.2, speed=0, stills=[0.72, 1.32, 1.5, 1.9, 2.6, 3.4]),
    "winded": dict(clip="idle_winded", seconds=3.6, speed=0, stills=[1.0, 1.2, 1.4, 1.8, 2.0, 2.2]),
    "idle": dict(clip="idle", seconds=3.0, speed=0, stills=[1.2, 1.5, 1.8, 2.1, 2.4, 2.8]),
}
# plays: (seconds, effect[, slot[, attach]]) of what C# starts. slot None: at the horse's place.
CODE = {
    "arrive": dict(clip="gallop", loops=True, seconds=2.6, speed=[[0, 0], [0.45, 0], [1.3, 10], [3, 12]], quiet=True, still=True,
                   plays=[(0.0, "arrive-gather"), (0.45, "arrive-trail", None, True)], stills=[0.2, 0.4, 0.6, 0.8, 1.1, 1.5], shown=(0.45, 99)),
    # The same when nobody says beforehand where the horse will appear: its body is there first, and already running.
    "arrive_late": dict(clip="gallop", loops=True, seconds=2.6, speed=[[0, 2], [0.35, 8], [0.8, 12], [3, 12]], quiet=True, still=True,
                        plays=[(0.05, "arrive-burst"), (0.15, "arrive-trail", None, True)], stills=[0.08, 0.2, 0.35, 0.55, 0.9, 1.3]),
    "leave": dict(clip="idle", seconds=2.0, speed=0, quiet=True, plays=[(0.3, "leave-scatter")], stills=[0.2, 0.4, 0.55, 0.75, 1.0, 1.3], shown=(0, 0.4)),
    "downed": dict(clip="death", hold=3.2, seconds=4.0, speed=0, quiet=True, plays=[(0.0, "downed-embers")], stills=[1.0, 1.6, 2.2, 2.8, 3.4, 3.9]),
    "revive": dict(clip="rise", seconds=3.4, speed=0, quiet=True, plays=[(0.0, "revive-rise")], stills=[0.2, 0.5, 0.8, 1.2, 1.7, 2.4]),
}
# person: a stand-in body (x, z); its effects are given as places (x, y, z) in the scene.
CODE.update({
    "trample": dict(clip="gallop", loops=True, seconds=2.0, speed=12.0, start=12.5, person=(0.55, 0), stills=[0.95, 1.05, 1.15, 1.3, 1.5, 1.8],
                    plays=[(0.92, "trample-hit", (0.55, 0.0, 0.0))]),
    "kickhit": dict(clip="kick", seconds=2.0, speed=0, person=(0, -2.55), stills=[0.53, 0.57, 0.63, 0.73, 0.9, 1.2],
                    plays=[(0.55, "blow-hit", (0, 1.15, -2.35))]),
    "steel": dict(clip="kick", seconds=2.0, speed=0, person=(0, -2.55), stills=[0.57, 0.63, 0.7, 0.8, 0.95, 1.1],
                  plays=[(0.55, "blow-hit", (0, 1.15, -2.35)), (0.55, "steel-sparks", (0, 1.15, -2.35))]),
})
# camera: eye and target from the horse (right, up, ahead), field of view. The game's own camera sits about 5 m behind the rider.
VIEWS = {
    "side": dict(eye=(7.0, 1.7, 0.4), target=(0, 0.85, 0.1), fov=42),
    "hoof": dict(eye=(3.2, 0.8, -1.9), target=(0, 0.45, 0.35), fov=48),
    "rider": dict(eye=(1.0, 3.1, -5.4), target=(0.2, 1.5, 2.6), fov=60),
    "far": dict(eye=(17.0, 2.1, -11.0), target=(0, 1.0, 0), fov=40),
    "far30": dict(eye=(26.0, 3.0, 15.0), target=(0, 1.0, 0), fov=40),
    "nose": dict(eye=(1.9, 2.0, 3.3), target=(0, 2.0, 1.9), fov=40),
    "nose_above": dict(eye=(2.4, 3.5, 4.4), target=(0, 1.6, 2.3), fov=40),    # the ground behind the nose, as a player looks at it
    "front": dict(eye=(4.4, 1.5, 6.6), target=(0, 1.0, 0.7), fov=48),
    "fire": dict(eye=(5.6, 1.7, 5.4), target=(0, 0.9, 0.2), fov=50, still=True),
    "fire15": dict(eye=(11.0, 2.0, 11.0), target=(0, 0.9, 1.5), fov=45, still=True),
    "hit": dict(eye=(4.2, 1.4, -4.6), target=(0, 1.0, -1.6), fov=50),
    "spot": dict(eye=(6.0, 1.7, -3.5), target=(0, 0.8, 0.6), fov=52, still=True, at=0),
    "back": dict(eye=(4.4, 1.3, -5.4), target=(0, 0.8, -1.2), fov=45),
    "game": dict(eye=(1.3, 3.9, -7.0), target=(0.2, 1.4, 2.6), fov=60),       # the game's camera behind and above the rider
    "side15": dict(eye=(15.0, 2.2, -1.0), target=(0, 1.0, 0.6), fov=45),
    # The owner who blew the horn: the horse appears 22 m off and runs to them; the camera hangs behind their shoulder.
    "owner": dict(eye=(1.7, 3.2, 27.0), target=(0.2, 1.3, 4.0), fov=60, still=True, at=0),
}
