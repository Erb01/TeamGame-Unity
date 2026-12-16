"""Courier Dash v4 city layout generator.

Writes Data/city.json that Editor/CPCityBuilder.cs turns into a Unity scene.
Units are metres. +Z runs south toward the Alatau mountains, +X is east.
The avenue runs along Z; cross streets run along X at z = 70, 150, 230.

Node fields (all optional except name/kind/pos):
  kind   box | cyl | model | empty
  model  key of an imported FBX (see MODELS in CPCityBuilder)
  mat    material key (see MATERIALS in CPCityBuilder)
  pos    box/cyl: centre; model/empty: ground point
  size   box/cyl: full size; model: fit box (uniform scale, see fit)
  fit    model fit mode: h (height), l (longest horizontal), box (all)
  yaw    degrees around Y
  col    box | none | trunk | bounds
  role   '', obstacle, moving, ladder, vehicle, ped, light, bounds
  route  -1 shared city, 0/1/2 only active during that route
  data   extra floats (paths, motion, ladder top)
"""
import json, math, sys, random

R = random.Random(42)
nodes = []

def add(**n):
    n.setdefault('kind', 'box'); n.setdefault('route', -1)
    for k in ('pos', 'size'):
        if k in n: n[k] = [round(float(v), 3) for v in n[k]]
    if 'data' in n: n['data'] = [round(float(v), 3) for v in n['data']]
    nodes.append(n); return n

def box(name, c, s, mat, col='box', **kw): return add(name=name, kind='box', pos=c, size=s, mat=mat, col=col, **kw)
def slab(name, x0, x1, y0, y1, z0, z1, mat, **kw):
    return box(name, ((x0+x1)/2, (y0+y1)/2, (z0+z1)/2), (x1-x0, y1-y0, z1-z0), mat, **kw)
def cyl(name, c, s, mat, col='box', **kw): return add(name=name, kind='cyl', pos=c, size=s, mat=mat, col=col, **kw)
def model(name, key, ground, size, fit='h', yaw=0, col='bounds', **kw):
    return add(name=name, kind='model', model=key, pos=ground, size=size, fit=fit, yaw=yaw, col=col, **kw)

CROSS = [70, 150, 230]
SIDEWALK = 0.15

# ---------------------------------------------------------------- ground & roads
slab('Ground', -140, 160, -0.6, -0.02, -90, 360, 'grass')
slab('Avenue', -8, 8, -0.5, 0.0, -90, 360, 'road4')
for zc in CROSS:
    slab('Cross street W', -140, -8, -0.49, 0.0, zc-6, zc+6, 'road4', uvswap=1, uv=[12, 6])
    slab('Cross street E', 8, 160, -0.49, 0.0, zc-6, zc+6, 'road4', uvswap=1, uv=[12, 6])
    for z in (zc-8, zc+8):   # zebras across the avenue
        slab('Zebra avenue', -8, 8, -0.01, 0.012, z-2, z+2, 'zebra', col='none')
    for x in (11, -11):       # zebras across the cross street on both sidewalks
        slab('Zebra cross', x-2.5, x+2.5, -0.01, 0.012, zc-6, zc+6, 'zebra', col='none', uvswap=1, uv=[12, 5])

# sidewalks and plots (raised paving between cross streets)
edges = [-90] + [z for zc in CROSS for z in (zc-6, zc+6)] + [360]
for i in range(0, len(edges), 2):
    z0, z1 = edges[i], edges[i+1]
    slab('Sidewalk E', 8, 16, -0.4, SIDEWALK, z0, z1, 'paving')
    slab('Sidewalk W', -16, -8, -0.4, SIDEWALK, z0, z1, 'paving')
    slab('Yard E', 16, 160, -0.4, SIDEWALK - 0.02, z0, z1, 'paving')
    slab('Yard W', -140, -16, -0.4, SIDEWALK - 0.02, z0, z1, 'paving')
    for x in (8.1, -8.1):  # kerbs
        slab('Kerb', x-0.1, x+0.1, -0.2, SIDEWALK + 0.04, z0, z1, 'concrete')

# ---------------------------------------------------------------- buildings
def panel(name, x0, x1, z0, z1, h, facade, shop=None, parapet='EW', props=(), route=-1):
    slab(name, x0, x1, 0, h - 0.25, z0, z1, facade, route=route)
    slab(name + ' roof', x0 - 0.05, x1 + 0.05, h - 0.25, h, z0 - 0.05, z1 + 0.05, 'roof', route=route)
    if shop:
        slab(name + ' shopfront', x0 - 0.06, x0 - 0.01, SIDEWALK, 3.8, z0 + 0.3, z1 - 0.3, shop, col='none', route=route)
        slab(name + ' awning', x0 - 1.4, x0, 3.6, 3.75, z0 + 1, z1 - 1, 'awning', route=route)
    t = 0.18
    if 'E' in parapet: slab(name + ' parapet', x1 - t, x1, h, h + 0.55, z0, z1, 'concrete', route=route)
    if 'W' in parapet: slab(name + ' parapet', x0, x0 + t, h, h + 0.55, z0, z1, 'concrete', route=route)
    if 'N' in parapet: slab(name + ' parapet', x0, x1, h, h + 0.55, z0, z0 + t, 'concrete', route=route)
    if 'S' in parapet: slab(name + ' parapet', x0, x1, h, h + 0.55, z1 - t, z1, 'concrete', route=route)
    for p in props: roof_prop(p, h)
    return h

def roof_prop(p, h):
    kind, x, z = p[0], p[1], p[2]
    if kind == 'ac':     box('AC unit', (x, h + 0.45, z), (1.1, 0.9, 0.8), 'ac', role='obstacle')
    elif kind == 'acrow':
        for i in range(p[3]): box('AC unit', (x, h + 0.45, z + i * 1.3), (0.8, 0.9, 1.1), 'ac', role='obstacle')
    elif kind == 'vent': cyl('Vent pipe', (x, h + 0.6, z), (0.6, 1.2, 0.6), 'metal')
    elif kind == 'stair':  # stairwell exit box, 2.6 m: climb it with a mantle
        box('Stairwell exit', (x, h + 1.3, z), (3.0, 2.6, 3.0), 'concrete')
        box('Stairwell door', (x - 1.52, h + 1.05, z), (0.06, 2.1, 1.1), 'door', col='none')
    elif kind == 'tank':
        cyl('Water tank', (x, h + 1.6, z), (2.2, 2.2, 2.2), 'metal')
        for dx in (-0.7, 0.7):
            box('Tank leg', (x + dx, h + 0.25, z), (0.15, 0.5, 1.8), 'metal')
    elif kind == 'dish': cyl('Satellite dish', (x, h + 0.6, z), (0.9, 0.1, 0.9), 'white', col='none', rot=[60, 0, 0])
    elif kind == 'antenna':
        cyl('Antenna mast', (x, h + 2.0, z), (0.08, 4.0, 0.08), 'metal', col='none')
        box('Antenna arm', (x, h + 3.4, z), (1.6, 0.05, 0.05), 'metal', col='none')
    elif kind == 'skylight': box('Skylight', (x, h + 0.35, z), (2.0, 0.7, 1.4), 'glass', role='obstacle')
    elif kind == 'crates':
        box('Crate', (x, h + 0.5, z), (1.0, 1.0, 1.0), 'wood', role='obstacle')
        box('Crate', (x + 0.15, h + 1.5, z + 0.1), (1.0, 1.0, 1.0), 'wood', role='obstacle')
    elif kind == 'billboard':
        for dz in (-3, 3): box('Billboard post', (x, h + 2.2, z + dz), (0.2, 4.4, 0.2), 'metal')
        box('Billboard', (x, h + 3.6, z), (0.25, 2.8, 8.0), 'billboard', col='box')

# East block A: depot + two panel buildings (rooftop line x 16..34)
box('Depot pavilion', (24, 2.05, -4), (16, 4.1, 20), 'facade_white')
slab('Depot roof', 15.95, 32.05, 3.95, 4.2, -14.05, 6.05, 'roof')
slab('Depot shopfront', 15.92, 15.98, SIDEWALK, 3.8, -13.6, 5.6, 'shop_market', col='none')
slab('Depot awning', 14.4, 16, 3.5, 3.65, -12, 4, 'awning')
roof_prop(('acrow', 28, -10, 3), 4.2)
roof_prop(('crates', 24, 5.0), 4.2)            # step up to A2 (2.2 m higher)
# climbing aid from the street: alley between depot (ends z 6) and A2 (starts z 8)
box('Alley crate', (17.6, SIDEWALK + 0.5, 7.0), (1.0, 1.0, 1.0), 'wood', role='obstacle')
box('Alley crate stack', (19.2, SIDEWALK + 1.0, 7.0), (1.2, 2.0, 1.2), 'wood', role='obstacle')
panel('Panel A2', 16, 34, 8, 30, 6.4, 'facade_beige', shop='shop_cafe', parapet='E',
      props=[('ac', 22, 14), ('vent', 30, 20), ('dish', 31, 27), ('stair', 30, 12)])
panel('Panel A3', 16, 34, 33, 62, 7.6, 'facade_white', shop='shop_market', parapet='E',
      props=[('acrow', 21, 38, 3), ('skylight', 26, 48), ('tank', 30, 55), ('antenna', 31, 40)])

# Crossing 1: steel walkway over the street (rails are solid)
slab('Skywalk deck', 23.6, 25.6, 7.45, 7.6, 61.5, 78.5, 'grate')
for x in (23.65, 25.55):
    slab('Skywalk rail', x - 0.04, x + 0.04, 7.6, 8.65, 61.5, 78.5, 'metal')
for z in (64, 70, 76):
    box('Skywalk hanger', (24.6, 8.1, z), (2.2, 0.08, 0.08), 'metal', col='none')

# East block B
panel('Panel B1', 16, 34, 78, 100, 7.6, 'facade_grey', shop='shop_cafe', parapet='E',
      props=[('ac', 20, 84), ('ac', 28, 93), ('stair', 30, 82)])
panel('Panel B2', 16, 34, 103, 120, 9.8, 'facade_beige', parapet='EW',
      props=[('acrow', 26, 105, 2), ('vent', 21, 115), ('dish', 31, 112)])
box('Ledge crate stack B2', (25, 8.1, 98.5), (2.4, 1.0, 1.2), 'wood', role='obstacle')  # helper on B1 for the 2.2 m step
panel('Panel B3', 16, 34, 123, 142, 7.0, 'facade_white', shop='shop_market', parapet='E',
      props=[('ac', 21, 128), ('billboard', 32, 133)])
# external fire stairs on B3 south face: roof -> street (street route can climb too)
for i in range(7):
    y = 7.0 - (i + 1) * 1.0
    slab('Fire stair landing', 26 + i * 1.1, 27.2 + i * 1.1, y - 0.1, y, 142, 143.6, 'grate')
slab('Fire stair rail', 25.9, 34, 0, 7.9, 143.55, 143.62, 'metal', col='none')

# Crossing 2 + 3: crane-hung steel plates (moving platforms)
box('Crane plate 1', (21, 6.92, 145.5), (3.0, 0.16, 3.0), 'hazard', role='moving', data=[0, 0, 9, 6.0, 32.4])
box('Crane plate 2', (21, 7.52, 225.5), (3.0, 0.16, 3.0), 'hazard', role='moving', data=[0, 0, 9, 6.5, 32.4])

# East block C: construction site (two concrete frames, scaffolding, crane, lift)
def frame(name, z0, z1, levels, hole=None):
    for y in levels:
        if hole:
            hx0, hx1, hz0, hz1 = hole
            slab(name + ' slab', 18, hx0, y - 0.3, y, z0, z1, 'concrete')
            slab(name + ' slab', hx1, 34, y - 0.3, y, z0, z1, 'concrete')
            slab(name + ' slab', hx0, hx1, y - 0.3, y, z0, hz0, 'concrete')
            slab(name + ' slab', hx0, hx1, y - 0.3, y, hz1, z1, 'concrete')
        else:
            slab(name + ' slab', 18, 34, y - 0.3, y, z0, z1, 'concrete')
    top = max(levels)
    for x in (18.3, 26, 33.7):
        for z in [z0 + 0.3] + [zz for zz in range(int(z0) + 6, int(z1) - 2, 6)] + [z1 - 0.3]:
            box(name + ' column', (x, (top - 0.3) / 2, z), (0.45, top - 0.3, 0.45), 'concrete')
    for z in (z0 + 0.05, z1 - 0.05):
        for y in levels:
            box(name + ' rebar', (26, y + 0.6, z), (15.5, 0.04, 0.04), 'metal', col='none')
frame('Frame C1', 158, 186, [3.5, 7.0])
frame('Frame C2', 194, 222, [3.5, 7.0], hole=(19.4, 22.6, 198.4, 201.6))
slab('Balance beam', 25.8, 26.2, 6.8, 7.0, 186, 194, 'metal')          # I-beam between frames
slab('Beam plank', 30.4, 31.6, 6.88, 7.0, 186, 194, 'wood')            # safer wide plank
# scaffolding stairs on the avenue side of C1 (ramps up to 3.5 and 7.0)
add(name='Scaffold ramp 1', kind='box', pos=(17, 1.75, 168), size=(1.6, 0.12, 8.95), mat='wood', col='box', rot=[-23.6, 0, 0])
slab('Scaffold landing 1', 16.2, 18, 3.38, 3.5, 172, 174, 'wood')
add(name='Scaffold ramp 2', kind='box', pos=(17, 5.25, 178), size=(1.6, 0.12, 8.95), mat='wood', col='box', rot=[-23.6, 0, 0])
for z in range(163, 184, 4):
    cyl('Scaffold pipe', (16.15, 3.6, z), (0.08, 7.2, 0.08), 'metal', col='none')
    cyl('Scaffold pipe', (17.85, 3.6, z), (0.08, 7.2, 0.08), 'metal', col='none')
slab('Scaffold rail', 16.1, 16.2, 0.9, 8.0, 163, 183, 'metal')
# vertical lift in C2 for the construction route
box('Site lift', (21, 0.08, 200), (2.6, 0.16, 2.6), 'hazard', role='moving', data=[0, 6.92, 0, 7.0])
for x in (19.6, 22.4):
    cyl('Lift guide', (x, 4.6, 200), (0.12, 9.2, 0.12), 'metal', col='none')
# site office container on top of C2 (construction route delivery)
box('Site office', (29, 8.3, 214), (5.0, 2.6, 2.4), 'container_blue')
box('Site office door', (26.47, 8.05, 214), (0.06, 2.0, 1.0), 'door', col='none')
# crane
box('Crane mast', (21, 16.6, 190), (1.6, 33.2, 1.6), 'crane', col='box')
box('Crane jib', (21, 33.0, 188), (1.2, 1.2, 100), 'crane', col='none')
box('Crane cabin', (21, 31.4, 191.6), (1.8, 1.8, 1.8), 'glass', col='none')
box('Crane counterweight', (21, 31.6, 181), (2.4, 2.4, 4), 'concrete', col='none')
# site ground: sand, containers, pipes, cement bags, rebar
box('Container', (40, 1.45, 165), (2.44, 2.6, 6.06), 'container_red')
box('Container', (40, 4.05, 166), (2.44, 2.6, 6.06), 'container_blue')
box('Sand pile', (44, 0.8, 205), (6, 1.6, 6), 'sand', role='obstacle', col='box')
for i in range(4):
    cyl('Concrete pipe', (38 + i * 1.6, 0.9, 214), (1.5, 2.4, 1.5), 'concrete', rot=[0, 0, 90])
for i in range(3):
    box('Cement bags', (12.8, 0.55 + i * 0.3, 202 + i * 0.1), (1.2, 0.3, 0.8), 'sand', role='obstacle')
# site fence along the avenue sidewalk + covered pedestrian gallery (its roof is runnable)
slab('Site fence', 15.8, 16.0, SIDEWALK, 2.6, 158, 222, 'fence')
for z in range(158, 223, 4):
    box('Gallery post', (8.8, 1.3 + SIDEWALK, z), (0.12, 2.6, 0.12), 'metal')
slab('Gallery roof', 8.6, 16.0, 2.75, 2.9, 158, 222, 'wood')
slab('Gallery roof edge', 8.6, 8.8, 2.9, 3.1, 158, 222, 'hazard', col='box')
box('Pallet stack', (10.2, SIDEWALK + 0.6, 156.8), (1.2, 1.2, 1.0), 'wood', role='obstacle')

# East block D: delivery block
panel('Panel D1', 16, 34, 238, 262, 9.0, 'facade_beige', shop='shop_cafe', parapet='EWS',
      props=[('ac', 21, 245), ('vent', 27, 256)])
box('Penthouse', (28, 10.4, 248), (6, 2.8, 6), 'facade_white')
panel('Panel D2', 16, 34, 265, 300, 12.0, 'facade_grey', parapet='EWNS', props=[('tank', 26, 280), ('antenna', 30, 290)])
# street route: entrance canopy on D1
slab('Entrance canopy', 14.2, 16, 2.8, 2.95, 247, 253, 'awning')
box('D1 entrance door', (15.96, 1.35, 250), (0.06, 2.4, 1.6), 'door', col='none')

# West side: classic buildings (FBX) along the avenue, decorative but solid
west = ['Building1_Large', 'Building2_Small', 'Building3_Big', 'Building2_Large', 'Building1_Small', 'Building4', 'Building3_Small']
z = -60; i = 0
while z < 340:
    key = west[i % len(west)]; w = {'Building1_Large': 26, 'Building2_Large': 20, 'Building3_Big': 16, 'Building4': 16}.get(key, 13)
    if not any(abs(z + w / 2 - zc) < w / 2 + 7 for zc in CROSS):
        model('West ' + key, key, (-17.5, SIDEWALK, z + w / 2), (22, 30, w), fit='l', col='bounds', align=[1, -1, 0])
        z += w + 2
    else:
        z += 4
    i += 1
# Skyline: tall panel blocks behind (9 and 12 storeys)
for k, (x, z, h) in enumerate([(60, 20, 27), (62, 110, 33), (64, 200, 27), (58, 280, 36), (-62, 40, 30), (-60, 160, 36), (-64, 250, 27)]):
    panel('Tower %d' % k, x - 8, x + 8, z - 18, z + 18, h, ['facade_white', 'facade_grey', 'facade_beige'][k % 3], parapet='EWNS')

# ---------------------------------------------------------------- street furniture (east sidewalk is the street route)
for z in range(-30, 340, 22):
    if all(abs(z - zc) > 9 for zc in CROSS):
        add(name='Street lamp', kind='empty', pos=(8.7, SIDEWALK, z), role='lamp', data=[-1])
        add(name='Street lamp', kind='empty', pos=(-8.7, SIDEWALK, z + 11), role='lamp', data=[1])
trees = ['Tree1', 'Tree2', 'Tree3', 'PineTreeTall']
for z in range(-24, 340, 15):
    if all(abs(z - zc) > 10 for zc in CROSS) and not (150 < z < 226):
        k = trees[R.randrange(len(trees))]
        slab('Tree pit', 13.4, 15.4, SIDEWALK - 0.02, SIDEWALK + 0.12, z - 1, z + 1, 'concrete', col='none')
        model('Tree', k, (14.4, SIDEWALK, z), (3, 8.5 + R.random() * 3, 3), col='trunk')
        model('Tree', trees[R.randrange(len(trees))], (-14.4, SIDEWALK, z + 7), (3, 9, 3), col='trunk')
# traffic lights and pedestrian lights at every crossing
for zc in CROSS:
    # car signals over the lanes: avenue (axis 0) and cross street (axis 1)
    for (x, z, axis, ax, az, length) in ((8.7, zc - 11, 0, -1, 0, 7.5), (-8.7, zc + 11, 0, 1, 0, 7.5),
                                         (-14.5, zc - 7.5, 1, 0, 1, 5.0), (14.5, zc + 7.5, 1, 0, -1, 5.0)):
        add(name='Traffic signal', kind='empty', pos=(x, SIDEWALK, z), role='tlight', data=[axis, ax, az, length])
    for z in (zc - 6.8, zc + 6.8):
        add(name='Pedestrian signal', kind='empty', pos=(13.6, SIDEWALK, z), role='light', data=[1])
        add(name='Pedestrian signal', kind='empty', pos=(-13.6, SIDEWALK, z), role='light', data=[1])

# Bus stop (roof is a 2.7 m platform)
slab('Bus stop roof', 11, 15, 2.7, 2.85, 104, 112, 'glass')
for (x, z) in ((11.1, 104.2), (11.1, 111.8), (14.9, 104.2), (14.9, 111.8)):
    box('Bus stop post', (x, 1.4, z), (0.1, 2.6, 0.1), 'metal')
slab('Bus stop back', 14.85, 14.95, 0.5, 2.6, 104.2, 111.8, 'glass')
box('Bus stop bench', (14.2, 0.45 + SIDEWALK, 108), (0.6, 0.12, 4), 'wood', role='obstacle')
# Kiosk
box('Kiosk', (13.6, 1.45, 40), (2.4, 2.6, 3.2), 'container_red')
slab('Kiosk sign', 12.38, 12.4, 1.2, 2.6, 38.6, 41.4, 'shop_market', col='none')
# Cafe terrace with tables (vault over)
for z in (17, 20.5, 24):
    cyl('Cafe table', (12.6, 0.38 + SIDEWALK, z), (0.8, 0.76, 0.8), 'white', role='obstacle')
    cyl('Cafe umbrella', (12.6, 2.0, z), (2.2, 0.12, 2.2), 'awning', col='none')
    cyl('Umbrella pole', (12.6, 1.2, z), (0.05, 2.1, 0.05), 'metal', col='none')
# Benches, bins, electric box, hydrant
for z in (55, 92, 130, 248):
    box('Bench', (14.5, 0.45 + SIDEWALK, z), (0.6, 0.1, 2.0), 'wood', role='obstacle')
    box('Bench back', (14.8, 0.8 + SIDEWALK, z), (0.08, 0.5, 2.0), 'wood')
    cyl('Bin', (14.5, 0.45 + SIDEWALK, z + 1.8), (0.5, 0.9, 0.5), 'bin', role='obstacle')
box('Electric box', (12.2, 0.7 + SIDEWALK, 58), (0.9, 1.4, 0.6), 'metal', role='obstacle')
# Road works: barriers and cones on the east sidewalk (narrowing)
for z in (118, 121.5):
    box('Road works barrier', (11.5, 0.5 + SIDEWALK, z), (3.2, 1.0, 0.25), 'hazard', role='obstacle')
for k, z in enumerate((116, 119.5, 123, 126)):
    model('Traffic cone', 'TrafficCone', (9.5 + (k % 2) * 3.5, SIDEWALK, z), (0.5, 0.75, 0.5), col='bounds', role='obstacle')
slab('Road works pit', 10, 13, SIDEWALK - 0.02, SIDEWALK + 0.02, 119, 121, 'sand', col='none')
# Parked cars on the sidewalk (vault over them at a sprint)
for k, (z, key) in enumerate(((31, 'NormalCar1'), (86, 'SUV'), (136, 'NormalCar2'), (290, 'Taxi'))):
    model('Parked car', key, (10.6, SIDEWALK, z), (2.0, 1.6, 4.5), fit='l', yaw=0 if k % 2 else 180, col='bounds', role='obstacle')
# Dumpsters behind buildings (climb aids in yards)
for (x, z) in ((36, 30), (36, 120), (36, 255)):
    box('Dumpster', (x, 0.8, z), (1.8, 1.3, 2.6), 'container_blue', role='obstacle')
# Invisible world bounds
for (c, s) in (((-150, 20, 135), (2, 40, 470)), ((170, 20, 135), (2, 40, 470)), ((10, 20, -95), (330, 40, 2)), ((10, 20, 365), (330, 40, 2))):
    box('World bound', c, s, 'none', role='bounds')

# ---------------------------------------------------------------- traffic & pedestrians
cars = ['NormalCar1', 'NormalCar2', 'SUV', 'SportsCar', 'SportsCar2', 'Taxi', 'Cop', 'NormalCar1', 'SUV']
def lane(name, start, end, n, speed, axis):
    sx, sz = start; ex, ez = end
    for i in range(n):
        add(name=name, kind='model', model=cars[R.randrange(len(cars))], pos=(sx, 0, sz), size=(2.0, 1.6, 4.5), fit='l',
            role='vehicle', col='bounds', data=[sx, sz, ex, ez, speed + R.uniform(-1.2, 1.2), i / n, axis])
for x in (2, 6):
    lane('Car northbound', (x, -85), (x, 355), 4, 12, 0)

for x in (-2, -6):
    lane('Car southbound', (x, 355), (x, -85), 4, 12, 0)
for zc in CROSS:
    lane('Car eastbound', (-135, zc - 3), (155, zc - 3), 3, 11, 1)
    lane('Car westbound', (155, zc + 3), (-135, zc + 3), 3, 11, 1)

walkers = ['Male_Shirt', 'Male_Suit', 'Male_LongSleeve', 'Female_Casual', 'Female_Dress', 'Female_TankTop', 'Female_Alternative']
for k, (x, z0, z1) in enumerate(((9.6, -20, 27), (10.2, 44, 80), (10.0, 89, 102), (12.4, 128, 143), (12.3, 238, 300),
                                 (-11, -20, 60), (-11, 80, 140), (-12, 160, 220), (-11, 240, 300), (-12.6, 20, 64))):
    add(name='Pedestrian', kind='model', model=walkers[k % len(walkers)], pos=(x, SIDEWALK, z0), size=(0.6, 1.75, 0.6),
        fit='h', role='ped', col='none', data=[x, z0, x, z1, 1.25 + R.random() * 0.4, R.random()])

# ---------------------------------------------------------------- scenery: Alatau, Kok-Tobe tower
add(name='Alatau', kind='empty', pos=(0, 0, 900), role='mountains', data=[1400, 420, 260])
cyl('Kok-Tobe hill', (-260, 20, 620), (220, 40, 160), 'grass', col='none')
cyl('Kok-Tobe tower', (-260, 120, 620), (5, 200, 5), 'tower', col='none')
for y in (90, 150, 205):
    cyl('Tower ring', (-260, y, 620), (14, 2, 14), 'tower', col='none')

# ---------------------------------------------------------------- routes
def cp(z, street, roof, size=(48, 18, 10), cx=12):
    return {'center': [cx, 6, z], 'size': list(size), 'street': list(street), 'roof': list(roof)}

routes = [
    dict(id='market', title='Market Sprint', description='Street run past the cafe, bus stop and road works. Cross three streets with traffic.',
         limit=75, gold=36, silver=52, spawn=[11, SIDEWALK, -10], pickup=[11.5, SIDEWALK, -4], delivery=[15.2, SIDEWALK, 250],
         doorYaw=-90, checkpoints=[cp(80, (11, SIDEWALK, 82), (25, 7.6, 82)), cp(160, (11, SIDEWALK, 162), (25, 7.0, 162)), cp(240, (11, SIDEWALK, 243), (25, 9.0, 243))]),
    dict(id='rooftop', title='Rooftop Express', description='Penthouse delivery 9 m up. Skywalk, crane plates and the construction frames.',
         limit=90, gold=44, silver=62, spawn=[11, SIDEWALK, -10], pickup=[11.5, SIDEWALK, -4], delivery=[24.2, 9.0, 248],
         doorYaw=-90, checkpoints=[cp(80, (11, SIDEWALK, 82), (24.6, 7.6, 82)), cp(160, (11, SIDEWALK, 162), (26, 7.0, 164)), cp(240, (11, SIDEWALK, 243), (24, 9.0, 242))]),
    dict(id='construction', title='Construction Rush', description='Into the building site: scaffolding, the lift, the I-beam and the office container.',
         limit=100, gold=46, silver=66, spawn=[11, SIDEWALK, -10], pickup=[11.5, SIDEWALK, -4], delivery=[25.7, 7.0, 214],
         doorYaw=-90, checkpoints=[cp(80, (11, SIDEWALK, 82), (24.6, 7.6, 82)), cp(160, (11, SIDEWALK, 162), (26, 7.0, 164)), cp(196, (21, 0.2, 196), (26, 7.0, 196), size=(30, 18, 6), cx=24)]),
]

json.dump({'routes': routes, 'nodes': nodes}, open(sys.argv[1], 'w'), indent=0)
print(len(nodes), 'nodes')
