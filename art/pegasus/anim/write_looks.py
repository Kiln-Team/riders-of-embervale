# SPDX-License-Identifier: MIT
"""python3 write_looks.py: src/AirTables.cs from models/flight.json, the numbers src/AirLooks.cs works with. Run it after write_clips.py; a test compares the two files."""
import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
NAME = dict(glide='Glide', flap='Flap', flap_hard='FlapHard', hover='Hover', brake='Brake', hover_off='HoverOff', harder='Harder', easier='Easier', rein_in='ReinIn', stoop='Stoop', tuck='Tuck', unfurl='Unfurl', surge_up='SurgeUp', surge_again='SurgeAgain', leap_fly='LeapFly', hit_air='HitAir', hit_air_again='HitAirAgain', roll_left='RollLeft', roll_right='RollRight', takeoff='TakeOff', landing='Landing', crash='Crash', crash_down='CrashDown', water_off='WaterOff', water_in='WaterIn', takeoff_run='TakeOffRun', touchdown_run='TouchDownRun')


def table(rows):
    return '[' + ', '.join('(' + ', '.join(f'{x:g}' for x in r) + ')' for r in rows) + ']'


def main():
    d = json.load(open(os.path.join(ROOT, 'models', 'flight.json'), encoding='utf-8')); foot = d['footfalls']; out, glides = [], []
    for n, q in d['states'].items():
        c = list(q['clips'].values()); nose = sorted((x['climb'], x['noseUp']) for x in c if x['turn'] == 0); e = [f'Hold = {q["when"]["hold"]:g}', f'Bank = {q["bankAtTurn1"]:g}', f'Nose = {table(nose)}']
        if 'beats' in q:
            e += [f'BeatSeconds = {q["beatSeconds"]:g}', f'LeaveFrom = {q["leaveBetween"][0]:g}', f'LeaveTo = {q["leaveBetween"][1]:g}']
        glides = e if n == 'glide' else glides                     # a roll leans like the glide it comes from and goes into
        out.append((n, q['seconds'], True, q['blendIn'], e))
    for n, q in d['links'].items():
        if isinstance(q, dict):
            e = [f'From = AirLook.{NAME[q["from"]]}', f'Into = AirLook.{NAME[q["into"]]}', f'GoOverAt = {q["goOverAt"]:g}', f'Bank = {q["bankAtTurn1"]:g}', f'LeanAt = {table(q["leanAt"])}']
            if 'leanIn' in q:
                e.append(f'LeanIn = {q["leanIn"]:g}')
            if 'goOverInto' in q:
                (o, t), = q['goOverInto'].items(); e.append(f'Sooner = (AirLook.{NAME[o]}, {t:g})')
            out.append((n, q['seconds'], False, q['blendIn'], e))
    for n, q in d['moves'].items():
        if isinstance(q, dict):
            e = [f'GoOverAt = {q["goOverAt"]:g}', f'Into = AirLook.{NAME[q["into"]]}', f'Side = {q["side"]}', *(x for x in glides if x.startswith(('Bank', 'Nose')))] if 'side' in q else [f'GoOverAt = {q["goOverAt"]:g}', f'BodyUp = {table(q["bodyUp"])}'] if 'bodyUp' in q else [f'GoOverAt = {q["goOverAt"]:g}'] if 'beatsPerSecond' not in q else [f'BeatSeconds = {1 / q["beatsPerSecond"]:.4f}', f'BeatAtStart = {q["beatAtStart"]:g}'] + ([f'LeaveFrom = {q["leaveBetween"][0]:g}', f'LeaveTo = {q["leaveBetween"][1]:g}'] if 'leaveBetween' in q else [])
            out.append((n, foot[n]['seconds'], foot[n]['loop'], q['blendIn'], e))
    s, h, l, t = d['steering'], d['hover'], d['moves']['landing'], d['moves']['touchdown_run']; p = d['tilt']['pivot']
    const = [('Rein', s['reinPerSecond'], 'Per second: how fast the reins give way to a new wish, before the springs.'), ('TurnSpring', s['spring']['turn'], None), ('ClimbSpring', s['spring']['climb'], None), ('NoseUp', s['noseUpAtClimb1'], 'Degrees of the nose at climb 1.'), ('NoseDown', s['noseDownAtClimbMinus1'], 'Degrees of the nose below level at climb -1.'),
             ('HoverTurnRate', h['turnRateAtTurn1'], 'Degrees a second at turn 1 in the hover.'), ('HoverRise', h['riseAtClimb1'], 'Metres a second at climb 1 in the hover.'), ('HoverSink', h['sinkAtClimbMinus1'], 'Metres a second at climb -1 in the hover.'), ('RiderBlendIn', d['rider']['blendIn'], "Seconds in which the rider goes from one of these poses into the next. Kiln's own .15 throws their head about."),
             ('HoovesLeave', d['moves']['takeoff']['hoovesLeave'], 'Seconds into the take-off from a stand.'), ('LandingFrom', l['beginAt'], 'Metres over the ground at which the landing on the spot begins.'), ('LandingUpTo', l['beginUpTo'], 'As high it may begin; what is more than LandingFrom goes in its first .6 seconds.'),
             ('TouchDownSpeed', t['speed'], 'Metres a second over the ground of the legs in touchdown_run.'), ('TouchDownBelow', t['beginBelow'], 'Metres over the ground below which those legs begin to run.'), ('SinkPerMetre', t['sinkPerMetre'], 'Metres a second down for each metre of height, on the way to a touchdown at a run.'), ('SinkAtLeast', t['sinkAtLeast'], None), ('TakeOffSpeed', d['moves']['takeoff_run']['speed'], 'Metres a second over the ground of the legs in takeoff_run.')]
    text = ['// SPDX-License-Identifier: MIT', '// Made by art/pegasus/anim/write_looks.py from models/flight.json: change it there.', 'using System.Collections.Frozen;', 'using System.Numerics;', '', 'namespace WarHorse;', '', 'internal static partial class AirLooks', '{', "    /// <summary>What the body turns about when it leans, in its own axes: x right, y up, z forward, metres.</summary>",
            f'    internal static readonly Vector3 Pivot = new({abs(p[0]):g}f, {p[1]:g}f, {p[2]:g}f);']
    for n, v, say in const:
        text += [f'    /// <summary>{say}</summary>'] * bool(say) + [f'    internal const double {n} = {v:g};']
    text += ['', '    private static readonly FrozenDictionary<AirLook, AirState> Known = new Dictionary<AirLook, AirState>', '    {'] + [f'        [AirLook.{NAME[n]}] = new("{n}", {sec:g}, {"true" if loop else "false"}, {b:g})\n        {{\n            ' + ',\n            '.join(e) + ',\n        },' for n, sec, loop, b, e in out] + ['    }.ToFrozenDictionary();', '}', '']
    open(os.path.join(ROOT, 'src', 'AirTables.cs'), 'w', encoding='utf-8').write('\n'.join(text)); print(len(out), 'looks,', len(const), 'numbers')


if __name__ == '__main__':
    main()
