#!/usr/bin/env python3
"""Deterministic, original low-poly meshes. stdlib only; no service/credential required.

Writes editable mesh JSON (Unity, Y-up), OBJ/MTL, and self-contained GLB 2.0.
GLB uses the opposite Z direction and reversed winding for glTF's handedness.
"""
import argparse
import hashlib
import json
import math
import struct
from collections import OrderedDict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DEFAULT_OUT = ROOT / "unity/LivAyWorld2D/Assets/LivAyWorld/Art/AgentModels/Source"
PALETTE = OrderedDict([
    ("steel", ("#879BA9", .65, .38)), ("steel_light", ("#C5D3DC", .72, .32)),
    ("steel_dark", ("#3C5267", .55, .48)), ("royal_blue", ("#254D80", .05, .8)),
    ("blue_light", ("#3C6B9B", .05, .8)), ("brass", ("#D7AF58", .65, .4)),
    ("skin", ("#D6A27A", 0, .88)), ("skin_light", ("#E8BC94", 0, .85)),
    ("hair", ("#493228", 0, .95)), ("hair_light", ("#72513A", 0, .95)),
    ("eye", ("#222C35", 0, .7)), ("ivory", ("#F0DFBE", 0, .9)),
    ("cloth", ("#C9AA78", 0, .95)), ("green", ("#426B4C", 0, .95)),
    ("green_light", ("#668861", 0, .95)), ("green_dark", ("#2B4B39", 0, .95)),
    ("leather", ("#72503C", 0, .95)), ("leather_dark", ("#422F2A", 0, .95)),
    ("wood", ("#8C5D38", 0, .95)), ("wood_light", ("#AF7B4A", 0, .95)),
    ("wood_dark", ("#64452E", 0, .95)), ("stone", ("#96988B", 0, 1)),
    ("stone_light", ("#BCBBA7", 0, 1)), ("stone_dark", ("#737C78", 0, 1)),
])


def add(a, b): return tuple(x + y for x, y in zip(a, b))
def sub(a, b): return tuple(x - y for x, y in zip(a, b))
def mul(a, s): return tuple(x * s for x in a)
def dot(a, b): return sum(x * y for x, y in zip(a, b))
def cross(a, b): return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])
def unit(v): return mul(v, 1 / math.sqrt(dot(v, v)))
def rounded(v): return [round(x, 7) for x in v]
def rgb(hexcolor): return [int(hexcolor[i:i+2], 16)/255 for i in (1, 3, 5)]


class Model:
    def __init__(self, name): self.name, self.parts = name, OrderedDict()

    def part(self, name, position=(0, 0, 0)):
        if name not in self.parts:
            self.parts[name] = {"name": name, "position": list(position), "vertices": [], "normals": [], "groups": OrderedDict()}
        return self.parts[name]

    def face(self, part, vertices, material, outward):
        normal = cross(sub(vertices[1], vertices[0]), sub(vertices[2], vertices[0]))
        if dot(normal, normal) < 1e-14: return
        if dot(normal, outward) < 0:
            vertices = list(reversed(vertices)); normal = mul(normal, -1)
        normal = unit(normal)
        offset = len(part["vertices"])
        part["vertices"].extend(rounded(v) for v in vertices)
        part["normals"].extend([rounded(normal)] * len(vertices))
        indices = part["groups"].setdefault(material, [])
        for i in range(1, len(vertices)-1): indices.extend((offset, offset+i, offset+i+1))

    def box(self, p, center, size, mat, bevel=.012):
        hx, hy, hz = [s/2 for s in size]
        bevel = min(bevel, hx*.4, hy*.4, hz*.4)
        def ring(y, inset):
            x, z, b = hx-inset, hz-inset, max(.0001, bevel-inset*.5)
            return [add(center, (a, y, c)) for a, c in [(-x+b,-z),(x-b,-z),(x,-z+b),(x,z-b),(x-b,z),(-x+b,z),(-x,z-b),(-x,-z+b)]]
        rings = [ring(-hy, bevel), ring(-hy+bevel, 0), ring(hy-bevel, 0), ring(hy, bevel)]
        for lo, hi in zip(rings, rings[1:]):
            for i in range(8):
                vs = [lo[i], lo[(i+1)%8], hi[(i+1)%8], hi[i]]
                self.face(p, vs, mat, sub(mul(add(vs[0],vs[2]),.5), center))
        self.face(p, rings[0], mat, (0,-1,0)); self.face(p, rings[-1], mat, (0,1,0))

    def ellipsoid(self, p, center, scale, mat, sides=10, rings=6):
        def pt(i,j):
            t, a = math.pi*i/rings, math.tau*j/sides
            return add(center, (math.sin(t)*math.cos(a)*scale[0], math.cos(t)*scale[1], math.sin(t)*math.sin(a)*scale[2]))
        for i in range(rings):
            for j in range(sides):
                if i == 0: vs = [pt(0,j), pt(1,j), pt(1,j+1)]
                elif i == rings-1: vs = [pt(i,j), pt(rings,j), pt(i,j+1)]
                else: vs = [pt(i,j),pt(i+1,j),pt(i+1,j+1),pt(i,j+1)]
                self.face(p, vs, mat, sub(mul(add(vs[0],vs[-2]),.5),center))

    def tube(self, p, a, b, r1, r2, mat, sides=8):
        direction = unit(sub(b,a))
        u = unit(cross(direction, (0,1,0) if abs(direction[1]) < .9 else (1,0,0)))
        v = cross(direction,u)
        def ring(c,r): return [add(c,add(mul(u,math.cos(i*math.tau/sides)*r),mul(v,math.sin(i*math.tau/sides)*r))) for i in range(sides)]
        lo, hi = ring(a,r1), ring(b,max(.00001,r2))
        for i in range(sides):
            vs=[lo[i],lo[(i+1)%sides],hi[(i+1)%sides],hi[i]]
            self.face(p,vs,mat,sub(mul(add(vs[0],vs[2]),.5),mul(add(a,b),.5)))
        if r1: self.face(p,lo,mat,mul(direction,-1))
        if r2: self.face(p,hi,mat,direction)

    def panel(self,p,points,z,depth,mat):
        front=[(x,y,z-depth/2) for x,y in points]; back=[(x,y,z+depth/2) for x,y in points]
        self.face(p,front,mat,(0,0,-1));self.face(p,back,mat,(0,0,1))
        cx,cy=sum(x for x,y in points)/len(points),sum(y for x,y in points)/len(points)
        for i in range(len(points)):
            j=(i+1)%len(points)
            self.face(p,[front[i],front[j],back[j],back[i]],mat,(points[i][0]-cx,points[i][1]-cy,0))

    def data(self):
        parts=[]
        for p in self.parts.values():
            parts.append({k:v for k,v in p.items() if k!='groups'} | {"submeshes":[{"material":m,"indices":idx} for m,idx in p['groups'].items()]})
        return {"format":"livay.mesh/1", "name":self.name,"sourceAxes":"Unity Y-up; front -Z", "parts":parts}


def character(role):
    m=Model(role)
    body=m.part('Body',(0,.48,0));head=m.part('Head',(0,.77,-.005))
    arm_l=m.part('ArmL',(-.225,.665,0));arm_r=m.part('ArmR',(.225,.665,0))
    leg_l=m.part('LegL',(-.09,.365,0));leg_r=m.part('LegR',(.09,.365,0))
    guard=role=='guard'
    m.box(body,(0,.02,0),(.37,.38,.21),'royal_blue' if guard else 'ivory',.035)
    m.box(body,(0,-.12,0),(.34,.065,.23),'leather_dark',.012)
    m.box(body,(0,-.12,-.127),(.075,.055,.025),'brass',.008)
    m.tube(body,(0,.19,0),(0,.24,0),.082,.073,'skin')
    if guard:
        m.box(body,(0,.06,-.115),(.29,.23,.045),'steel',.025)
        m.box(body,(0,.115,-.143),(.22,.025,.018),'steel_light',.006)
        m.panel(body,[(-.04,.1),(.04,.1),(.055,.03),(0,-.015),(-.055,.03)],-.15,.012,'brass')
        # Split blue tabard hems.
        for x in (-.09,.09): m.box(body,(x,-.21,-.025),(.16,.17,.21),'royal_blue',.012)
    else:
        # Faceted open-front travelling cloak.
        for i in range(9):
            a,b=math.radians(-92+i*184/9),math.radians(-92+(i+1)*184/9)
            vs=[(.22*math.sin(a),.17,.14*math.cos(a)),(.28*math.sin(a),-.24,.22*math.cos(a)),
                (.28*math.sin(b),-.24,.22*math.cos(b)),(.22*math.sin(b),.17,.14*math.cos(b))]
            material=['green','green_light','green_dark'][i%3]
            m.face(body,vs,material,(math.sin((a+b)/2),0,math.cos((a+b)/2)))
            m.face(body,[add(v,(0,0,-.008)) for v in reversed(vs)],material,(-math.sin((a+b)/2),0,-math.cos((a+b)/2)))
        m.tube(body,(-.17,.18,-.13),(.19,-.19,-.14),.018,.018,'leather')
        m.box(body,(.21,-.17,-.04),(.18,.22,.14),'leather',.022)
        m.box(body,(.21,-.115,-.12),(.19,.075,.027),'leather_dark',.014)
        m.box(body,(.21,-.14,-.138),(.045,.045,.012),'brass',.004)
        m.ellipsoid(body,(0,.18,.035),(.20,.065,.15),'green',10,4)
    for side,p in [('L',arm_l),('R',arm_r)]:
        m.box(p,(0,-.095,0),(.135,.22,.15),'royal_blue' if guard else 'green',.025)
        if guard: m.ellipsoid(p,(0,-.005,0),(.12,.075,.105),'steel',8,4)
        m.box(p,(0,-.22,-.005),(.115,.095,.11),'leather' if guard else 'skin',.02)
    for p in (leg_l,leg_r):
        m.box(p,(0,-.13,0),(.13,.265,.135),'steel_dark' if guard else 'cloth',.018)
        m.box(p,(0,-.31,-.035),(.15,.105,.235),'leather_dark',.022)
        if guard: m.box(p,(0,-.19,-.075),(.12,.13,.035),'steel',.012)
    m.ellipsoid(head,(0,.09,0),(.145,.17,.125),'skin',12,7)
    m.box(head,(0,.045,-.116),(.13,.035,.023),'skin_light',.006)
    m.box(head,(0,.005,-.113),(.07,.012,.009),'leather',.003)
    m.ellipsoid(head,(0,.08,-.128),(.025,.035,.026),'skin_light',8,4)
    for x in (-.056,.056):
        m.box(head,(x,.115,-.116),(.049,.028,.014),'ivory',.004)
        m.box(head,(x,.115,-.126),(.020,.024,.006),'eye',.002)
        m.box(head,(x,.145,-.117),(.057,.015,.012),'hair',.004)
        m.ellipsoid(head,(math.copysign(.141,x),.08,0),(.024,.045,.032),'skin',8,4)
    if guard:
        # Helmet cap, brow, cheek guards and brass crest.
        m.ellipsoid(head,(0,.205,.012),(.167,.09,.145),'steel',12,5)
        m.box(head,(0,.181,-.115),(.32,.037,.09),'steel_light',.014)
        for x in (-.14,.14): m.box(head,(x,.093,.01),(.045,.16,.16),'steel',.016)
        m.box(head,(0,.285,.02),(.04,.055,.20),'brass',.009)
        shield=[(-.14,.08),(.14,.08),(.145,-.12),(0,-.29),(-.145,-.12)]
        m.panel(arm_l,[(x-.02,y) for x,y in shield],-.16,.045,'steel_light')
        m.panel(arm_l,[(x*.81-.02,y*.81-.02) for x,y in shield],-.188,.015,'royal_blue')
        m.panel(arm_l,[(-.02,.015),(.025,-.075),(-.02,-.165),(-.065,-.075)],-.201,.012,'brass')
        m.tube(arm_r,(.055,-.58,-.035),(.055,.53,-.035),.014,.014,'wood_dark')
        m.tube(arm_r,(.055,.47,-.035),(.055,.57,-.035),.026,.023,'brass')
        m.tube(arm_r,(.055,.55,-.035),(.055,.72,-.035),.052,0,'steel_light',4)
    else:
        m.ellipsoid(head,(0,.205,.03),(.15,.10,.13),'hair',10,5)
        m.box(head,(-.095,.15,-.075),(.09,.12,.09),'hair_light',.022)
        m.box(head,(.10,.14,.0),(.06,.15,.18),'hair',.022)
        m.ellipsoid(head,(.015,.13,.13),(.075,.08,.07),'hair_light',8,5)
    return m


def gate():
    m=Model('gate');frame=m.part('Frame');left=m.part('GateLeft',(-.46,0,0));right=m.part('GateRight',(.46,0,0))
    m.box(frame,(0,.035,0),(1.57,.07,.43),'stone_dark',.018)
    for side in (-1,1):
        for row in range(5):
            m.box(frame,(side*.61,.10+row*.19,0),(.29,.183,.35),['stone','stone_dark','stone_light'][(row+(side>0))%3],.015)
        m.box(frame,(side*.61,.97,0),(.34,.10,.40),'stone_light',.018)
    for i in range(11):
        a=math.pi*i/11+.012;b=math.pi*(i+1)/11-.012
        outer=.75 if i==5 else .72;inner=.49
        points=[(inner*math.cos(a),.96+inner*math.sin(a)),(outer*math.cos(a),.96+outer*math.sin(a)),
                (outer*math.cos(b),.96+outer*math.sin(b)),(inner*math.cos(b),.96+inner*math.sin(b))]
        m.panel(frame,points,0,.41 if i==5 else .34,'stone_light' if i==5 else ['stone','stone_dark','stone_light'][i%3])
    for side,part in [(-1,left),(1,right)]:
        hinge=side*.46
        for plank in range(5):
            x=hinge-side*(.047+plank*.087)
            height=.94+math.sqrt(max(0,.48**2-x*x))-.07
            m.box(part,(x-hinge,.07+height/2,0),(.081,height,.11),['wood','wood_light','wood_dark'][plank%3],.006)
            for grain in (-.017,.017): m.box(part,(x-hinge+grain,.13+height*.44,-.059),(.004,height*.68,.005),'wood_dark',.001)
        for y in (.32,.86):
            m.box(part,(-side*.225,y,-.074),(.43,.057,.034),'steel_dark',.009)
            for n in range(4):m.ellipsoid(part,(-side*(.075+n*.09),y,-.098),(.014,.014,.01),'steel_light',6,4)
        for y in (.20,.91):m.tube(part,(0,y-.055,0),(0,y+.055,0),.025,.025,'steel_dark')
        cx=-side*.36
        m.box(part,(cx,.66,-.09),(.063,.11,.018),'steel_dark',.009)
        for n in range(10):
            a,b=n*math.tau/10,(n+1)*math.tau/10
            m.tube(part,(cx+.034*math.cos(a),.63+.046*math.sin(a),-.117),
                   (cx+.034*math.cos(b),.63+.046*math.sin(b),-.117),.007,.007,'brass',5)
    return m


def export_obj(data, out):
    lines=['# Original generated LivAy model; Y-up','mtllib palette.mtl'];offset=1
    for part in data['parts']:
        lines.append('o '+part['name']);pos=part['position']
        for v in part['vertices']: lines.append('v '+' '.join(f'{x+y:.7f}' for x,y in zip(v,pos)))
        for n in part['normals']:lines.append('vn '+' '.join(map(str,n)))
        for submesh in part['submeshes']:
            lines.append('usemtl '+submesh['material'])
            idx=submesh['indices']
            for i in range(0,len(idx),3):lines.append('f '+' '.join(f'{j+offset}//{j+offset}' for j in idx[i:i+3]))
        offset+=len(part['vertices'])
    out.write_text('\n'.join(lines)+'\n')


def export_glb(data, out):
    binary=bytearray();views=[];accessors=[];meshes=[];nodes=[];materials=[]
    used=sorted({s['material'] for p in data['parts'] for s in p['submeshes']})
    for name in used:
        color,metal,rough=PALETTE[name]
        materials.append({'name':name,'pbrMetallicRoughness':{'baseColorFactor':rgb(color)+[1], 'metallicFactor':metal,'roughnessFactor':rough}})
    def accessor(values, component, kind, target, bounds=False):
        while len(binary)%4:binary.append(0)
        flat=[x for v in values for x in v] if kind=='VEC3' else values
        raw=struct.pack('<'+('f' if component==5126 else 'I')*len(flat),*flat)
        view=len(views);views.append({'buffer':0,'byteOffset':len(binary),'byteLength':len(raw),'target':target});binary.extend(raw)
        a={'bufferView':view,'componentType':component,'count':len(values),'type':kind}
        if bounds:a['min']=[min(v[i] for v in values) for i in range(3)];a['max']=[max(v[i] for v in values) for i in range(3)]
        accessors.append(a);return len(accessors)-1
    for part in data['parts']:
        vertices=[[x,y,-z] for x,y,z in part['vertices']];normals=[[x,y,-z] for x,y,z in part['normals']]
        pos=accessor(vertices,5126,'VEC3',34962,True);normal=accessor(normals,5126,'VEC3',34962)
        primitives=[]
        for submesh in part['submeshes']:
            indices=submesh['indices'];flipped=[]
            for i in range(0,len(indices),3):flipped.extend((indices[i],indices[i+2],indices[i+1]))
            primitives.append({'attributes':{'POSITION':pos,'NORMAL':normal},'indices':accessor(flipped,5125,'SCALAR',34963),'material':used.index(submesh['material'])})
        meshes.append({'name':part['name'],'primitives':primitives})
        x,y,z=part['position'];nodes.append({'name':part['name'],'mesh':len(meshes)-1,'translation':[x,y,-z]})
    gltf={'asset':{'version':'2.0','generator':'LivAy original procedural agent models v1'},'scene':0,
          'scenes':[{'nodes':list(range(len(nodes)))}],'nodes':nodes,'meshes':meshes,'materials':materials,
          'accessors':accessors,'bufferViews':views,'buffers':[{'byteLength':len(binary)}]}
    js=json.dumps(gltf,separators=(',',':')).encode();js+=b' '*((-len(js))%4);binary+=b'\0'*((-len(binary))%4)
    body=struct.pack('<II',len(js),0x4E4F534A)+js+struct.pack('<II',len(binary),0x004E4942)+binary
    out.write_bytes(struct.pack('<III',0x46546C67,2,12+len(body))+body)


def generate(output):
    output.mkdir(parents=True,exist_ok=True)
    models=[character('guard'),character('resident'),gate()];manifest={'version':1,'generator':'tools/generate-agent-models.py','materials':{},'models':[]}
    for name,(color,metal,rough) in PALETTE.items():manifest['materials'][name]={'color':rgb(color)+[1],'metallic':metal,'roughness':rough}
    mtl=[]
    for name,(color,metal,rough) in PALETTE.items():mtl.extend(['newmtl '+name,'Kd '+' '.join(map(str,rgb(color))),'Ns 30',''])
    (output/'palette.mtl').write_text('\n'.join(mtl))
    for model in models:
        data=model.data();meshpath=output/(model.name+'.mesh.json');meshpath.write_text(json.dumps(data,separators=(',',':'))+'\n')
        export_obj(data,output/(model.name+'.obj'));export_glb(data,output/(model.name+'.glb'))
        triangles=sum(len(s['indices'])//3 for p in data['parts'] for s in p['submeshes'])
        entry={'id':model.name,'mesh':meshpath.name,'parts':len(data['parts']),'triangles':triangles,
               'glb':model.name+'.glb','sha256':hashlib.sha256((output/(model.name+'.glb')).read_bytes()).hexdigest()}
        manifest['models'].append(entry);print(f'{model.name}: {triangles} triangles, {len(data["parts"])} mesh parts')
    (output/'manifest.json').write_text(json.dumps(manifest,indent=2)+'\n')


if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('--out',type=Path,default=DEFAULT_OUT)
    generate(parser.parse_args().out)
