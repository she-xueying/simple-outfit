"""Fitted wardrobe meshes. Run independently to leave the avatar and base look untouched.

Coordinates use the reference-sheet guides (X right, Y down, Z towards the camera).
Each garment is built once per fit. GarmentPass and the free camera share these GLBs.
"""
import json
from math import pi
from pathlib import Path
import numpy as np
from scipy.interpolate import PchipInterpolator
import models as m
import menswear

def gauss(x):
    return np.exp(-x*x)

def material(color, factor):
    return m.rgb(color)*np.asarray(factor)[...,None]

def pipe(points,radius,color):
    m.cord(points,radius,color,8)

def surface(rows, color, sculpt=None, count=108, samples=72, cap=True):
    # Circular sections: level, center X, center Z, half-width and half-depth.
    r=np.array(rows)
    levels=np.unique(np.r_[r[:,0],np.linspace(r[0,0],r[-1,0],count)])
    y=levels[:,None]
    a=np.arange(samples)[None,:]*2*pi/samples
    x,z,w,d=PchipInterpolator(r[:,0],r[:,1:])(y).transpose(2,0,1)
    u,v=np.sin(a),np.cos(a)
    p=np.stack([x+w*u,y+0*u,z+d*v],axis=2)
    c=sculpt(p,a,color) if sculpt else color
    m.grid(p,c if isinstance(c,str) else c.reshape(-1,3))
    if cap:
        for ring,sign in [(p[0],-1),(p[-1],1)]:
            m.mesh(np.vstack([ring,ring.mean(0)]),
                   [[samples,i,(i+sign)%samples] for i in range(samples)],color)
    return p

def save(name):
    # Reflect the construction Y axis and reverse winding once.
    for index,(points,faces,colors) in enumerate(m.parts):
        # Lift dark dyes gently and keep ivory trims below pure white.
        linear=np.clip(colors,0,1.0)
        grey=linear@np.array([.2126,.7152,.0722])
        cloth=.91*linear+.09*grey[:,None]
        cloth=.94*cloth+.011
        m.parts[index]=(points,faces,cloth)
        points[:,1]=floor-points[:,1]
        points/=scale
        points[:,1]-=8.04
        faces[:,[0,1]]=faces[:,[1,0]]
        assert np.isfinite(points).all()
    m.save(name,fitted=True)

def upper(item,col):
    roomy={'knit':0,'stripe':4,'cardigan':2,'sweat':8,
           'm_oxford':2,'m_halfzip':7,'m_jacket':6,'m_polo':1}[item]
    sweater=item=='sweat'
    stripe=item=='stripe'
    cardigan=item=='cardigan'
    rib='e1d1ba' if item=='knit' else '31435b' if stripe else '934756' if cardigan else '829687'
    if male:
        rib=menswear.TRIM[item]
    hem=(518 if male else 458)+roomy*2
    neck=241 if male else 248
    bust=80 if male else 61
    waist=72 if male else 51
    hip=83 if male else 69
    width=bust+roomy
    h=hip+roomy*.65
    under=waist+roomy*1.45
    # The raised back supports the ponytail, with extra room at the shoulder blades.
    rows=[[neck,0,-3,27 if male else 23,23],
        [neck+9,0,-3,51 if male else 38,32],
        [neck+20,0,-4,width-5,39],[neck+36,0,-4,width,45],
        [299,0,-1,width+1,49],[337,0,3,width,53+roomy*.34],
        [371,0,3,width-3,50+roomy*.39],
        [396,0,3,under+2,44+roomy*.42],
        [hem-33,0,2,h-3,51+roomy*.52],[hem-19,0,2,h+2,55+roomy*.5],
        [hem-14,0,2,h,55+roomy*.5],[hem-12,0,2,h-1,54+roomy*.5],
        [hem-1,0,2,h-1,54+roomy*.5],[hem,0,2,h-2,53+roomy*.5]]
    if male:
        rows[7][3]=max(77,rows[7][3])
        if item in ('m_jacket','m_oxford'):
            for row in rows[7:]:
                row[3]=max(row[3],h)
    else:
        rows[8][3]=.49*under+.51*h
        rows[1][3]+=6
        rows[2][0]-=3
        rows[2][3]+=2
    def fabric(p,a,c,sleeve=False,sign=1):
        y=p[:,:,1].copy()
        x=p[:,:,0].copy()
        u,v=np.sin(a),np.cos(a)
        end=wrist if sleeve else hem
        t=(end-y)
        band=t<= (18 if sleeve else 13)
        if item=='m_oxford' and not sleeve:
            p[:,:,1]+=9*np.cos(a)**2*gauss(t/16)
            band=t<=2
        # Lateral drag folds at the elbow or waist, softer vertical folds in the drape.
        weight=np.clip(t/33,0,1)*np.clip((y-275)/40,0,1)
        if sleeve:
            elbow=gauss((y-403)/31)
            folds=.86*np.sin(.21*y+2.4*v+sign*u)*elbow
            folds+=.74*np.sin(t*.28+2.3*u)*gauss((t-32)/14)
            folds+=.48*np.sin(4*a+.023*y)*weight
            occlusion=.20*np.maximum(0,-sign*u)**2
        else:
            side=abs(u)**2
            folds=1.05*np.sin(t*.17+3*v+1.46*u)*gauss((t-37)/22)*side
            folds+=.58*np.sin(.13*y+u*5)*gauss((y-324)/22)*side
            folds+=(.62+.09*roomy)*np.sin(6*a+.012*y+.81*v)*weight
            occlusion=.23*side*gauss((y-355)/84)
            if not male:
                p[:,:,2]-=7*gauss((y-347)/35)*np.maximum(-v,0)**3
            p[:,:,1]+=np.maximum(v,0)**2*6*gauss((y-neck)/15)+1.45*u*u*gauss(t/31)
        folds*=1+.021*roomy
        p[:,:,0]+=u*folds
        p[:,:,2]+=v*folds
        # Matte cloth, fine knit ribbing and contact occlusion at the trims.
        shade=1.01-occlusion-.105*gauss((t-(19 if sleeve else 14))/2.4)
        shade+=.029*folds
        shade-=.11*gauss((y-neck-10)/6)
        if not sleeve:
            shade-=.09*gauss((abs(x)-width+3)/10)*gauss((y-327)/52)
        color=material(c,shade)
        if item=='m_polo':
            piping=(abs(y-317)<2.3)|(abs(y-326)<2.3)
            color=np.where(piping[:,:,None],material('eadfc4',shade),color)
        if item=='m_halfzip':
            panel=(y>312)&(y<348)
            trim=(y>=348)&(y<354)
            color=np.where(panel[:,:,None],material('3c5064',shade),color)
            color=np.where(trim[:,:,None],material('ac714f',shade),color)
        if stripe:
            # Align stripes by actual height across sleeves and torso.
            cream=(y>305)&(y<end-17)&(((y-305)%24)<7.6)
            color=np.where(cream[:,:,None],material('efe9df',shade),color)
        return np.where(band[:,:,None],material(rib,shade*(.97+.023*np.cos(24*a))),color)
    torso=surface(rows,col,fabric,248 if stripe else 131,108)
    # Rounded crewneck with a recessed inner edge and raised rib-knit binding.
    nw=27 if male else 23
    def trim(p,a,c):
        p[:,:,1]+=6*np.maximum(0,np.cos(a))**2
        return material(c,.96+.024*np.sin(24*a)+p[:,:,1]*0)
    surface([[neck-2,0,-3,nw-1,22],[neck,0,-3,nw+1,24],
             [neck+5,0,-3,nw+10,28.6],[neck+7,0,-3,nw+11.4,29.1]],rib,trim,9,96)
    for s in [-1,1]:
        center=92 if male else 102
        shoulder=74 if male else 62
        broad=22 if male else 18
        cuff=14.3+roomy*.25
        top=255 if male else 260
        rows=[[top,s*(shoulder-19),-2,4,8],
              [top+6,s*(shoulder-11),-2,broad-6,17],
              [top+15,s*(shoulder-4),-2,broad-1+roomy*.3,22],
              [top+29,s*shoulder,-2,broad+roomy*.3,24],
              [304,s*(shoulder+4),-2,broad+roomy*.43,25+roomy*.44],
              [350,s*(shoulder+7),0,broad+roomy*.39,24+roomy*.43],
              [387,s*(85 if male else 75),0,18+roomy*.36,21+roomy*.47],
              [419,s*(89 if male else 80),3,19+roomy*.46,22+roomy*.42],
              [wrist-38,s*(center-4),12,17+roomy*.45,20+roomy*.35],
              [wrist-23,s*(center-1),16,16+roomy*.44,19+roomy*.28],
              [wrist-19,s*center,17,cuff+2,18],[wrist-17,s*center,17,cuff,16.8],
              [wrist-1,s*center,18,cuff,16.9],[wrist,s*center,18,cuff-1,16]]
        surface(rows,col,lambda p,a,c:fabric(p,a,c,True,s),232 if stripe else 112,72)
    front=PchipInterpolator(torso[:,0,1],torso[:,0,2])
    if male:
        menswear.shirt_details(item,torso,hem,pipe,surface)
    if cardigan:
        levels=np.linspace(neck+12,hem-1,28)
        for x in [-5.5,5.5]:
            pipe([[x,y,front(y)+.7] for y in levels],.83,'713a48')
        for y in np.linspace(neck+22,hem-22,6):
            m.ell(0,y,float(front(y))+1.5,4,4,1.76,'e0bb8b')
            m.ell(0,y,float(front(y))+3,2.23,2.23,.82,'ae785c')
    if sweater:
        for s in [-1,1]:
            pipe([[s*x,y,front(y)+.8] for x,y in [(14,neck+17),(9,neck+23),(0,neck+32)]],.75,'81907e')
    save(item)


def trousers(item,c):
    wide=item in ('wide','m_cargo')
    jeans=item in ('denim','m_denim')
    tailoring=item in ('dress','straight','m_suit','m_chinos')
    waist=445 if male else 416
    hip=81 if male else 77
    half=73 if male else 55
    center=39 if male else 34
    end=933 if male else 938
    bottom={'wide':34,'denim':23,'straight':27,'dress':24,
            'm_suit':24,'m_chinos':25,'m_cargo':29,'m_denim':28}[item]+(2 if male else 0)
    top=540 if male else 515
    inner=39 if male else 36
    shade='b09c80' if wide else '4a6686' if jeans else '292830' if item=='straight' else '66473d'
    if male:
        shade=menswear.TRIM[item]
    for s in [-1,1]:
        rows=[[waist,s*half*.5,1,half*.5,39],[waist+15,s*(half+3)*.5,1,(half+3)*.5,41],
              [top-27,s*hip*.5,0,hip*.5,53],[top,s*hip*.5,-2,hip*.5,54],
              [top+56,s*(center+1),-3,inner,44],[655,s*center,1,inner-2 if wide else inner-6,37],
              [711,s*center,4,bottom if wide else bottom+1.3,34 if wide else 29],
              [770,s*center,0,bottom+1,bottom+6],[866,s*center,-4,bottom,bottom+3],
              [end-24,s*center,-4,bottom+.6,bottom+3],[end-4,s*center,-3,bottom,bottom+3],
              [end,s*center,-3,bottom-.5,bottom+2]]
        def drape(p,a,col):
            y=p[:,:,1]
            u,v=np.sin(a),np.cos(a)
            b=np.clip((top+67-y)/78,0,1)
            b=b*b*(3-2*b)
            # Join the two legs into a single elliptical waist above the crotch.
            f=(1+s*u)*pi/4
            width=np.interp(y,[waist,waist+16,top-27,top],[half,half+3,hip,hip])
            z=np.interp(y,[waist,waist+16,top-35,top],[39,41,53,54])
            p[:,:,0]=p[:,:,0]*(1-b)+b*s*(width*np.sin(f)-.14)
            p[:,:,2]=p[:,:,2]*(1-b)+b*(np.sign(v)*np.cos(f)*z-1)
            drag=.81*np.sin(y*.15+u*3.7+s*v)*gauss((y-714)/20)
            drag+=1.03*np.sin(y*.18+s*3*u+v)*gauss((y-end+24)/16)
            drag+=.7*np.cos(y*.13+3.5*s*u)*gauss((y-top-31)/24)
            drag*=.34 if wide else .89 if jeans else .63
            ridge=gauss(u/.12)
            folds=(drag+(.75 if wide else .26)*np.sin(5*a+y*.009)+.97*ridge*tailoring)*(1-b)
            p[:,:,0]+=u*folds
            p[:,:,2]+=v*folds
            light=1+.032*folds-.21*np.maximum(0,-s*u)**2*(1-b)-.11*gauss((y-end+6)/2)
            light-=.21*gauss((y-(520 if male else 461))/21)
            light+=.12*jeans*gauss((y-627)/78)*v*v
            light-=.085*gauss(v/.06)
            return material(col,light)
        leg=surface(rows,c,drape,166,80)
        pipe(leg[::5,20 if s==1 else 60,:],.64,shade)
        if male:
            menswear.trouser_details(item,s,leg,c,pipe,surface)
        if jeans:
            for j in [0,1]:
                pipe([[s*(half*.4),waist+17,35+j],[s*half*.69,waist+39,36+j],
                      [s*hip*.93,top-30,21+j]],.66,'b09a75')
            # Trace the stitching along the actual rear leg instead of a flat pocket.
            seam=[]
            for dx,dy in [(18,-18),(18,10),(35,24),(53,10),(53,-18),(18,-18)]:
                row=leg[np.argmin(abs(leg[:,0,1]-top-dy))]
                back=row[row[:,2]<0]
                seam.append([s*dx,top+dy,back[np.argmin(abs(back[:,0]-s*dx)),2]-.9])
            pipe(seam,1.1,'b29978')
    surface([[waist-2,0,0,half+.5,40],[waist+13,0,0,half+4.1,42],
             [waist+15,0,0,half+4,41.8]],shade,count=6)
    m.ell(0,waist+7,42,4,4,2,'b39566')
    # Taper all layers together under the sweater, including seams and hardware.
    for vertices,_,_ in m.parts:
        y=vertices[:,1]
        ease=np.interp(y, [443,487,520,540,568] if male else [416,458,480,505,545],
                           [.91,.90,.93,.95,1.] if male else [.92,.95,.97,1.,1.])
        vertices[:,0]*=ease
        vertices[:,2]*=ease**1.75
    save(item)

def pleated_skirt(item,c):
    waist,hem=414,726
    def pleats(p,a,col):
        y=p[:,:,1].copy()
        t=(y-waist)/(hem-waist)
        open_out=np.clip((t-.05)/.34,0,1)
        open_out=open_out**2*(3-2*open_out)
        phase=20*a+.23*np.sin(3*a)*t
        # A rounded outer fold and a narrower, slightly darker return.
        wave=np.cos(phase)-.21*np.cos(2*phase)
        depth=(1.4+2.9*t)*open_out*wave
        p[:,:,0]+=depth*np.sin(a)
        p[:,:,2]+=depth*np.cos(a)
        p[:,:,1]+=t**3*(1.25*wave+1.35*np.cos(4*a))
        shade=1-.17*gauss((y-464)/19)-.09*gauss((y-hem+5)/2)
        shade-=open_out*(.17*gauss((wave+1.18)/.48)+.05*(1-wave))
        return material(col,shade)
    surface([[waist,0,0,50,32],[432,0,0,54,35],[458,0,0,63,42],
             [510,0,0,77,54],[584,0,1,89,65],[667,0,1,104,72],
             [hem-3,0,1,113,76],[hem,0,1,112.5,75.6]],c,pleats,84,240,False)
    surface([[waist,0,0,51,33],[waist+3,0,0,52,34],
             [waist+17,0,0,55,36],[waist+19,0,0,54.8,35.7]],'968c9f',count=8)
    save(item)

def footwear(item,c):
    sport=item in ('trainer','m_runner')
    boot=item in ('boot','m_desert')
    sole='ddd7cc' if sport else '30262a' if boot else '201f24'
    h=15 if sport else 10
    for s in [-1,1]:
        x=s*(39 if male else 34)
        def shoe(rows,color):
            def toe(p,a,col):
                u,v=np.sin(a),np.cos(a)
                p[:,:,0]=x+(p[:,:,0]-x)*np.maximum(abs(u),1e-6)**(-.20)+s*1.4*v
                p[:,:,2]+=.08*v*(1-v*v)*50
                y=p[:,:,1]-floor
                light=1-.15*gauss((y+h)/2.6)+.034*v
                light-=.08*gauss((y+h-4)/1.5)
                if sport:
                    light-=.22*gauss((y+38)/9)*np.maximum(v,0)**2
                if boot:
                    light-=.13*gauss((y+58)/3)
                return material(col,light)
            surface([[floor+y,x,z,w,d] for y,z,w,d in rows],color,toe,26,72)
        shoe([[-h,17,24.5,59],[-h+3,17,26,61],[-4,17,26,61],[-1,17,25,60],[0,17,23,58]],sole)
        shoe([[-(89 if boot else 65),-4,15,17],[-(85 if boot else 61),-4,18,19],[-50,-4,19,21],[-43,1,22,32],
              [-37,8,22.5,42],[-30,15,24,56],[-h,17,25,60]],c)
        if male:
            menswear.shoe_details(item,x,s,floor,pipe,shoe)
        elif sport:
            m.ell(x,floor-51,17,14,10,5,'dfd7cd')
            for j in range(4):
                y=floor-44+j*4.2
                z=33+j*10
                for dx in [-12,12]:
                    m.ell(x+dx,y+1,z-4,2.3,2.1,2.3,'ada294')
                pipe([[x-12,y+1,z-4],[x,y,z+3],[x+12,y+1,z-4]],1.32,'fffaf2')
            pipe([[x-20,floor-21,59],[x-14,floor-24,72],[x,floor-26,75],
                  [x+14,floor-24,72],[x+20,floor-21,59]],.96,'c9bfb2')
        else:
            pipe([[x-21,floor-19,56],[x-15,floor-27,68],[x,floor-28,74],
                  [x+15,floor-27,68],[x+21,floor-19,56]],1.1,'705444' if boot else '534c4c')
            if boot:
                shoe([[-72,-4,19.6,21.1],[-65,-4,19.7,21.5]],'674434')
                m.ell(x+s*15,floor-68,13,3.2,4,2.6,'b59363')
            else:
                m.ell(x,floor-35,58,18,3,5,'473d3a')
                pipe([[x-10,floor-35,63],[x+10,floor-35,63]],1.56,'c19d69')
    save(item)

def accessory(item,c):
    x=92 if male else 102
    if male:
        menswear.accessory(item,c,x,wrist,pipe,surface)
    elif item=='chain':
        for s in [-1,1]:
            pipe([[s*a,b,z] for a,b,z in [(24,248 if male else 255,7),(25,264,33),
                  (23,280,42),(19,302,50),(12,319,55),(0,332,59)]],1.37,c)
        m.ell(0,341,59,8,10,3,'d4ae6f')
        m.ell(0,341,61,5.5,7.2,2,'eee4cc')
    elif item=='watch':
        surface([[wrist-16,-x,17,17.2,19.5],[wrist-2,-x,17,17.3,19.6]],c,count=6)
        m.ell(-x,wrist-9,37,12,12,4,'c69d65')
        m.ell(-x,wrist-9,40,10,10,2,'f7ebd5')
        for a in np.arange(12)*pi/6:
            pipe([[-x+r*np.sin(a),wrist-9+r*np.cos(a),41.8] for r in [7.8,9]],.27,'9d7851')
        for dx,dy in [(-4,-3),(2,-7)]:
            pipe([[-x,wrist-9,42.1],[-x+dx,wrist-9+dy,42.1]],.49,'3c3331')
        m.ell(-x,wrist-9,42.6,1,1,.5,'bd8f52')
    else:
        y=wrist+83
        cx=x+17
        def leather(p,a,col):
            for i,k in [(0,cx),(2,18)]:
                v=p[:,:,i]-k
                p[:,:,i]=k+v*(1.25-.25*abs(v)/(20 if i==0 else 58))
            return material(col,.94+.06*np.cos(a*2)+.025*np.sin(.065*p[:,:,1]))
        surface([[y,cx,18,14,49],[y+4,cx,18,16,51],[y+61,cx,18,22,58],
                 [y+70,cx,18,21,56],[y+73,cx,18,19,53]],c,leather,37,80)
        for s in [-1,1]:
            pipe([[cx+s*13,y+7,-14],[x+2+s*5,y-30,1],[x-1+s*5,y-39,19],
                  [x+2+s*5,y-30,37],[cx+s*13,y+7,50]],3.3,'875139')
            for z in [-14,50]:
                m.ell(cx+s*13,y+8,z,4,4,4,'d2ae74')
        for s in [-1,1]:
            pipe([[cx+s*13,y+9,-24],[cx+s*17,y+19,-9],[cx+s*19,y+24,18],
                  [cx+s*17,y+19,45],[cx+s*13,y+9,60]],1.13,'875139')
        m.ell(cx+18,y+23,18,3,5,10,'dfbe8d')
    save(item)

def generate(roles=('female','male')):
    global male,scale,floor,wrist
    items=json.loads(Path('data/catalog.json').read_text(encoding='utf-8'))['items']
    palette=dict(knit='f4e6d4',stripe='394c66',cardigan='ac5969',sweat='9cb09d',
                 straight='42414a',denim='7691ac',wide='dacbb7',dress='826158',
                 trainer='f6f2eb',loafer='363239',boot='775543')
    makers=dict(top=upper,bottom=trousers,shoes=footwear,extra=accessory)
    for role in roles:
        m.role=role
        male=role=='male'
        floor=982 if male else 989
        scale=56.9 if male else 57.6
        wrist=520 if male else 506
        for piece in items:
            if role not in piece['roles']:
                continue
            name=piece['model']
            if piece.get('set'):
                from reference_wear import build
                build(piece, surface, pipe, save)
                continue
            make=pleated_skirt if name=='pleated' else makers[piece['slot']]
            make(name,palette.get(name,piece['color']))

if __name__=='__main__':
    import argparse
    parser=argparse.ArgumentParser()
    parser.add_argument('--role',choices=('male','female'))
    role=parser.parse_args().role
    generate([role] if role else ('female','male'))
