"""Fitted meshes for the three confirmed reference looks. All dimensions use atlas units."""
import numpy as np
from scipy.interpolate import PchipInterpolator
import models as m
from math import pi

WHITE='fcf8f5'
NAVY='303852'
BLACK='292529'
GOLD='d6b48f'

def curve(rows, heights):
    a=np.array(rows)
    return PchipInterpolator(a[:,0],a[:,1:])(heights)

def panel(p,color):
    n,k,_=p.shape
    a=np.arange((n-1)*k)
    a=a[a%k!=k-1]
    m.mesh(p.reshape(-1,3),np.stack([a,a+1,a+k+1,a+k],1),
           color if isinstance(color,str) else color.reshape(-1,3))

def tint(c,shade):
    return m.rgb(c)*shade[...,None]

def upper(key,c,surface,pipe):
    girl=key in ('tank','crop')
    outer=key in ('hood','varsity','crop')
    open_front=key in ('varsity','crop')
    hood=key=='hood'
    team=key=='varsity'
    if girl:
        rows=([[250,32,25],[256,56,36],[267,63,43],[290,66,49],[334,66,58],[373,61,53],[397,62,51],[410,60,48]]
            if outer else [[280,49,42],[306,57,46],[339,59,52],[393,51,41],[427,54,37]])
    elif outer:
        rows=[[248,34,29],[257,65,40],[277,84,48],[329,85,60],[412,84,60],
              [477,88,63],[491,87,62],[495,86,62],[512,86,62]]
    else:
        rows=[[247,31,26],[258,54,33],[278,74,42],[320,77,48],[414,74,49],[493,82,58],[535,85,60]]
    y=np.linspace(rows[0][0],rows[-1][0],180)[:,None]
    w,d=curve(rows,y[:,0]).T
    w,d=w[:,None],d[:,None]
    gap=np.interp(y,[rows[0][0],rows[0][0]+28,rows[-1][0]],[31 if girl else 32,14,22 if girl else 24])
    spread=np.arcsin(np.clip(gap/w,0,.98)) if open_front else 0
    a=spread+np.linspace(0,1,128)[None,:]*(2*pi-2*spread)
    u,v=np.sin(a),np.cos(a)
    t=rows[-1][0]-y
    fold=.85*np.cos(7*a+.014*y)+1.15*np.sin(.15*t+3*v)*np.exp(-((t-29)/21)**2)
    yy=y+0*u
    if key=='tank': yy+=(22*v**2+16*u**8)*np.exp(-(y-280)/36)
    if hood: yy+=20*np.maximum(v,0)**2*np.exp(-(y-248)/32)
    if not outer and not girl: yy+=11*np.maximum(v,0)**2*np.exp(-(y-247)/26)
    if open_front: yy+=26*np.maximum(v,0)**3*np.exp(-(y-rows[0][0])/24)
    shape=np.stack([(w+fold)*u,yy,2+(d+fold)*v],2)
    shade=1-.19*u*u+.046*fold-.08*(t<14)
    shade-=.12*np.exp(-((t-16)/3)**2)
    if open_front: shade-=.11*np.exp(-((abs(w*u)-gap)/7)**2)*np.maximum(v,0)
    colour=tint(c,shade)
    if team:
        stripe=(((t>5)&(t<10))|((t>15)&(t<20)))&(abs(shape[:,:,0])>39)
        colour[stripe]=m.rgb(WHITE)
    panel(shape,colour)
    pipe(shape[0],2.6 if outer else 1.6,c)
    if open_front:
        for idx in (0,-1):
            edge=shape[:,idx]
            pipe(edge,3.5,c)
            for j in np.linspace(17,176,7 if team else 4).astype(int):
                x,h,z=edge[j]
                m.ell(x,h,z+3.6,2.6,2.6,1.6,'77747a' if team else 'ead6c5')
            if team:
                sign=1 if idx==0 else -1
                pipe([[sign*68,402,44],[sign*75,459,38]],1.4,'202639')
        if team:
            arc=shape[0].copy()
            arc[:,1]-=4
            arc[:,1]+=18*np.maximum(0,arc[:,2]/30)
            pipe(arc,6.7,NAVY)
            pipe(arc+[0,-.5,5.7],2.1,WHITE)
    if key=='tank':
        for sign in [-1,1]:
            pipe([[sign*39,300,34],[sign*43,267,23],[sign*44,259,11],[sign*44,259,-11],
                  [sign*42,269,-22],[sign*39,300,-31]],3.1,c)
        return
    if hood:
        m.ell(0,281,-52,62,42,28,'c5bfbe')
        for s in [-1,1]:
            pipe([[s*4,270,37],[s*42,255,25],[s*50,248,-5],[s*31,245,-39],[0,244,-54]], [5,12,14,13,12],c)
            pipe([[s*18,267,47],[s*19,319,66],[s*21,365,66]],1.45,WHITE)
            m.ell(s*21,364,66,1.9,4,2,'fefbf8')
        heights=np.linspace(411,490,42)
        patch=curve([[411,48],[444,64],[490,67]],heights)
        x=patch*np.linspace(-1,1,44)
        z=5+63*np.sqrt(1-(x/90)**2)
        pocket=np.stack([x,heights[:,None]+x*0,z],2)
        panel(pocket,tint('dbd5d5',1-.12*(x/64)**2))
        for edge in [pocket[:,0],pocket[:,-1],pocket[0]]: pipe(edge,.86,'c6bebe')
    for s in [-1,1]:
        end=506 if girl else 458 if team else 520 if hood else 365
        if girl:
            arm=[[258,51,0,6,8],[273,64,0,21,22],[353,72,0,22,26],
                 [428,85,6,21,24],[478,99,14,20,23],[489,102,16,14,17],[506,102,17,14,17]]
        elif not outer:
            arm=[[260,60,0,5,10],[280,75,0,19,22],[333,80,0,21,24],[365,82,0,20,24]]
        else:
            arm=[[251,58,0,7,11],[269,77,0,24,26],[316,84,0,26,29],[382,87,1,23,27],
                 [end-30,90,11,25,27],[end-18,92,14,23,23],[end-15,92,14,17,21],[end,93,15,17,21]]
        def sleeve(p,a,col):
            level=p[:,:,1]
            b=end-level
            fold=1.25*np.cos(.23*b+2*np.cos(a))*np.exp(-((b-40)/25)**2)
            p[:,:,0]+=fold*np.sin(a)
            p[:,:,2]+=fold*np.cos(a)
            rgb=tint(col,1+.064*fold-.12*(b<16)-.14*np.maximum(0,-s*np.sin(a)))
            if team:
                stripe=((b>6)&(b<11))|((s*np.sin(a)>.74)&(s*np.sin(a)<.93)&(b>63)&(level>276))
                stripe|=(abs(level-313+22*s*np.sin(a))<7)&(np.cos(a)>.1)
                rgb[stripe]=m.rgb(WHITE)
            return rgb
        surface([[h,x*s,z,w,d] for h,x,z,w,d in arm],c,sleeve,120,80)
        if team:
            pipe([[s*37,252,17],[s*66,259,21],[s*87,264,23],[s*98,282,19]],2.2,WHITE)

def bottoms(key,c,surface,pipe):
    denim=key=='blue'
    short=key=='shorts'
    y0=414 if denim else 455
    end=670 if short else 943 if denim else 907
    half=55 if denim else 70
    hip=74 if denim else 82
    for s in [-1,1]:
        def leg(p,a,col):
            y=p[:,:,1]
            u,v=np.sin(a),np.cos(a)
            merge=np.clip((566-y)/38,0,1)
            merge=merge**2*(3-2*merge)
            f=(1+s*u)*pi/4
            width=np.interp(y,[y0,y0+20,508],[half,half+4,hip])
            depth=np.interp(y,[y0,y0+20,508],[40,43,51])
            p[:,:,0]=(1-merge)*p[:,:,0]+merge*s*(width*np.sin(f)-.65)
            p[:,:,2]=(1-merge)*p[:,:,2]+merge*depth*np.cos(f)*np.sign(v)
            b=end-y
            fold=1.35*np.sin(b*.19+u*3)*np.exp(-((b-31)/18)**2) if not short else 0
            p[:,:,2]+=fold*v
            shade=.99-.21*u*u*(1-merge)+.052*fold-.15*np.exp(-((b-7)/1.7)**2)
            shade-=.12*np.exp(-((y-(y0+18))/4)**2)
            if denim: shade+=.105*v*v*np.exp(-((y-665)/137)**2)
            return tint(col,shade)
        rows=[[y0,half*.5,0,half*.5,39],[509,hip*.5,0,hip*.5,51],[566,hip*.5,0,hip*.5-1,45]]
        if short:
            rows.extend([[649,44,1,41,44],[end,44,1,41,44]])
        elif denim:
            rows.extend([[726,35,1,32,36],[891,36,-3,34,37],[921,36,-3,35,38],[end,36,-3,32,36]])
        else:
            rows.extend([[710,40,4,34,36],[847,41,0,32,34],[882,41,0,30,32],
                         [890,41,0,24,25],[893,41,0,19,20],[end,41,0,18,20]])
        surface([[y,s*x,z,w,d] for y,x,z,w,d in rows],c,leg,159,96)
        if short:
            for y,h,w,col in [(567,80,16,c),(565,22,17,'655e60')]:
                z=37 if h==80 else 44
                surface([[y,s*69,z,w-2,8],[y+3,s*69,z,w,10],[y+h-4,s*69,z,w,10],
                         [y+h,s*69,z,w-2,8]],col,count=18)
                pipe([[s*54,y+h-2,z+6],[s*69,y+h,z+10],[s*84,y+h-2,z+6]],1,'494245')
        if denim:
            pipe([[s*28,431,39],[s*35,446,37],[s*56,458,24]],.95,'efe3d5')
            pipe([[s*22,415,38],[s*24,438,41]],2.5,'a6b8ce')
    surface([[y0,0,0,half+1,41],[y0+16,0,0,half+5,44]],'a5b7cc' if denim else c,count=9)
    if denim:
        m.ell(0,422,42,4,4,2,GOLD)
        pipe([[6,432,45],[6,478,51],[1,483,51]],.83,'dfd6d0')

def shoes(key,c,surface,pipe):
    floor=989 if key=='lace' else 982
    dark=key=='run'
    sole='272529' if dark else 'ba9980' if key=='cream' else 'ebcbb0'
    for s in [-1,1]:
        x=(34 if key=='lace' else 41)*s
        def form(rows,dye):
            surface([[floor+y,x,z,w,d] for y,z,w,d in rows],dye,count=33)
        form([[-6,17,26,61],[-2,17,26,61],[0,17,25,59]],sole)
        form([[-17,17,25,60],[-13,17,26,61],[-5,17,26,61]],WHITE)
        form([[-63,0,16,19],[-58,0,18,21],[-46,1,20,29],[-33,14,24,52],[-24,17,25,59],[-15,17,25,60]],c)
        m.ell(x,floor-50,17,14,13,7,'b5b2b6' if dark else 'f4ebdf')
        for j in range(5):
            y=floor-49+4.6*j
            z=27+9.7*j
            pipe([[x-10,y,z-4],[x,y,z+2],[x+10,y,z-4]],1.7,BLACK if dark else WHITE)
        for side in (-1,1):
            for j in range(2):
                pipe([[x+side*19,floor-41,7+j*14],[x+side*24,floor-23,21+j*14]],2.8,WHITE)
        m.ell(x,floor-5,77,9,4,2,sole)
        pipe([[x-20,floor-20,55],[x-13,floor-25,69],[x,floor-26,75],[x+13,floor-25,69],[x+20,floor-20,55]],1.9,'555059' if dark else 'ebded3')

def accessories(key,c,surface,pipe):
    if key=='socks':
        for s in [-1,1]:
            def rib(p,a,col):
                return tint(col,.97+.03*np.sin(38*a)+p[:,:,1]*0)
            surface([[837,s*41,-3,18,21],[842,s*41,-3,18,21],[888,s*41,0,14,17],
                     [919,s*41,1,14,17],[935,s*41,3,14,17]],c,rib,41,98)
    if key=='silver':
        for s in [-1,1]:
            line=[[s*29,238,15],[s*28,253,31],[s*22,268,49],[s*11,283,55],[0,286,57]]
            pipe(line,2,'928c87')
            for h in np.arange(239,286,2.6):
                z=np.interp(h,[238,253,268,283,286],[15,31,49,55,57])
                x=np.interp(h,[238,253,268,283,286],[29,28,22,11,0])
                m.ell(s*x,h,z+1,1.9,2.1,1.45,'e9e6df')
    if key=='time':
        surface([[489,94,14,15,18],[501,94,14,15,18]],c,count=6)
        m.ell(100,495,30,11,11,5,'bdb8b4')
        m.ell(100,495,33,9,9,4,BLACK)
        for a in np.arange(12)*pi/6:
            m.ell(100+7*np.sin(a),495+7*np.cos(a),36,.62,.62,.6,WHITE)
        pipe([[96,492,37],[100,495,37],[104,490,37]],.65,WHITE)
    if key=='cap':
        surface([[100,0,0,2,2],[104,0,0,22,26],[120,0,0,43,47],
                 [138,0,0,51,53],[154,0,0,52,55]],c,count=40)
        m.ell(0,100,0,4.6,2,4.6,NAVY)
        x,z=np.meshgrid(np.linspace(-1,1,51),np.linspace(0,1,20))
        brim=np.stack([48*x,146+11*x*x+8*z,22+z*(57-31*x*x)],2)
        panel(brim,'25283b')
        pipe(brim[-1],1.6,'202437')
        pipe([[-8,126,51],[0,126,52],[8,126,51]],1.18,'d6d4d1')
    if key=='band':
        arc=np.linspace(-1.55,1.55,69)
        pipe(np.stack([46*np.sin(arc),172-55*np.cos(arc),12+17*np.cos(arc)],1),
             list(2.8+2.8*np.cos(arc)),c)
    if key=='purse':
        # The handle rests in the existing hand. Shallow curved opening, rounded base.
        def mouth(p,a,col):
            p[:,:,1]+=10*np.cos(a)**2*np.exp(-((p[:,:,1]-650)/18)**2)
            return col
        surface([[646,104,14,33,12],[665,104,14,39,16],[700,104,14,43,17],
                 [710,104,14,41,15],[715,104,14,34,12]],c,mouth,52)
        pipe([[72,649,14],[96,561,17],[103,552,17],[111,563,17],[136,649,14]],2,'ebdacc')
        for x in [72,136]:m.ell(x,646,14,3,4,3,GOLD)
        pipe([[73,655,20],[67,699,22],[79,711,23],[129,711,23],[142,699,22],[135,655,20]],1.2,'e5d5c7')
    if key in ('mini','side'):
        def square(p,a,col):
            for i,center,f in [(0,x,np.sin(a)),(2,z,np.cos(a))]:
                p[:,:,i]=center+(p[:,:,i]-center)*np.maximum(abs(f),1e-7)**(-.52)
            return col
        if key=='mini':
            x,z=10,72
            pipe([[-47,255,-4],[-46,265,40],[-21,318,64],[7,370,69]],2.3,c)
            pipe([[-47,255,-4],[-38,267,-48],[8,283,-59],[43,269,-47],[47,255,-4],
                  [46,274,39],[21,322,54],[19,369,69]],2.1,c)
            surface([[367,x,z,16,6],[372,x,z,18,8],[411,x,z,18,8],[415,x,z,14,6]],c,square,36)
            surface([[367,x,z,17,9],[385,x,z,18,10],[390,x,z,13,10]],'413d40',square,20)
            m.ell(x,391,z+11,4,2,1.3,'bcada4')
        else:
            x,z=-78,46
            pipe([[53,254,-3],[49,263,39],[14,318,65],[-39,391,61],[-77,443,47]],2.9,c)
            pipe([[53,254,-3],[44,271,-53],[-36,389,-61],[-83,443,-37],[-87,465,25],[-85,465,43]],2.8,c)
            surface([[437,x,z,6,9],[443,x,z,9,13],[478,x,z,12,18],[486,x,z,10,16]],c,square,30)
            m.ell(x,440,z+8,2,4,2,'bcb5af')

def build(piece,surface,pipe,save):
    key=piece['model'][4:]
    make=dict(top=upper,bottom=bottoms,shoes=shoes,extra=accessories)[piece['slot']]
    make(key,piece['color'],surface,pipe)
    save(piece['model'])

if __name__=='__main__':
    import json
    from pathlib import Path
    import wardrobe as w
    for piece in json.loads(Path('data/catalog.json').read_text(encoding='utf8'))['items']:
        if not piece.get('set'):continue
        m.role=piece['roles'][0]
        w.male=m.role=='male'
        w.floor,w.scale=(982,56.9) if w.male else (989,57.6)
        build(piece,w.surface,w.pipe,w.save)

