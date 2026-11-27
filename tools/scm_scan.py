# scm_scan.py - brute-force scan of VC main.scm for pickup opcodes.
# Pattern for 0213: 13 02 | 01 <model:int32> | 01 <type:int32> | 06 <x:float> | 06 <y:float> | 06 <z:float>
import struct, sys, collections, math, os

path = sys.argv[1] if len(sys.argv) > 1 else r"D:\桌面\罪恶都市\data\main.scm"
data = open(path, "rb").read()
print("file", path, "size", len(data))


def f32(b, o):
    return struct.unpack_from("<f", b, o)[0]


def scan(op, nargs):
    """nargs: list of ('i'|'f') after the two fixed int args."""
    hits = collections.Counter()
    samples = []
    pat = bytes([op & 0xFF, (op >> 8) & 0xFF])
    start = 0
    while True:
        i = data.find(pat, start)
        if i < 0:
            break
        start = i + 1
        try:
            o = i + 2
            if data[o] != 0x01: continue
            a = struct.unpack_from("<i", data, o + 1)[0]
            if not (0 <= a <= 5000): continue
            o += 5
            if data[o] != 0x01: continue
            b = struct.unpack_from("<i", data, o + 1)[0]
            if not (0 <= b <= 64): continue
            o += 5
            vals = []
            ok = True
            for t in nargs:
                if data[o] != 0x06:
                    ok = False; break
                v = f32(data, o + 1)
                if math.isnan(v) or abs(v) > 5000:
                    ok = False; break
                vals.append(v)
                o += 5
            if not ok: continue
            hits[(a, b)] += 1
            if len(samples) < 12:
                samples.append((i, a, b, vals))
        except Exception:
            continue
    return hits, samples


for op, nargs, name in ((0x0213, ['f', 'f', 'f'], "CREATE_PICKUP"),
                        (0x032B, ['f', 'f', 'f'], "CREATE_PICKUP_WITH_AMMO?")):
    hits, samples = scan(op, nargs)
    print("\n==", name, hex(op), "hits", sum(hits.values()), "distinct", len(hits))
    bytype = collections.Counter()
    for (m, t), n in hits.items():
        bytype[t] += n
    print("types:", dict(sorted(bytype.items())))
    for s in samples:
        print("  off=0x%X model=%d type=%d pos=%s" % (s[0], s[1], s[2], [round(v, 2) for v in s[3]]))
    top = hits.most_common(20)
    print("top:", [(m, t, n) for (m, t), n in top])
