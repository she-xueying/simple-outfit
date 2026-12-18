"""Produce static, pre-fitted GLBs in studio coordinates, front facing +Z."""
import numpy as np, json, struct
from pathlib import Path
from scipy.interpolate import PchipInterpolator
from figure import Figure, bell, CubicSpline, CHIN, CROWN, FLOOR
from math import sin,cos,pi
from functools import lru_cache

@lru_cache(None)
def rgb(c):
    return (np.array(list(bytes.fromhex(c)))/255.)**2.2

parts=[]
def mesh(v,faces,c):
    v=np.array(v,float)
    f=np.asarray(faces,int)
    if f.shape[1]==4:
        f=np.vstack([f[:,[0,1,2]],f[:,[0,2,3]]])
    col=rgb(c) if isinstance(c,str) else c
    parts.append((v,f,np.broadcast_to(col,v.shape)))

def grid(v,c):
    n,m,_=v.shape
    a=np.arange((n-1)*m)
    b=a//m*m+(a+1)%m
    mesh(v.reshape(-1,3),np.stack([a,b,b+m,a+m],1),c)

def loft(rows,c,fold=0,steps=50,N=64,exp=1):
    # [height, x center, z center, width radius, depth radius]
    r=np.array(rows)
    y=np.unique(np.r_[np.linspace(r[0,0],r[-1,0],steps),r[:,0]])[:,None]
    x,z,w,d=PchipInterpolator(r[:,0],r[:,1:])(y).transpose(2,0,1)
    a=np.arange(N)*2*pi/N
    wave=1+fold*(.48*np.sin(13*a+y)+.36*np.sin(7*a-1.3*y)+.27*np.cos(5*a+4*y))
    def power(k):return np.sign(k)*abs(k)**exp
    v=np.stack([x+w*wave*power(np.sin(a)),y+np.zeros_like(a),z+d*wave*power(np.cos(a))],2)
    colors=c(v) if callable(c) else c
    grid(v,colors)
    for ring,sign in [(v[0],-1),(v[-1],1)]:
        mesh(np.vstack([ring,ring.mean(0)]),[[N,i,(i+sign)%N] for i in range(N)],colors[0] if callable(c) else c)

def ell(x,y,z,w,h,d,c):
    a=np.linspace(-pi/2+.0001,pi/2-.0001,17)
    loft([[y+h*sin(t),x,z,w*cos(t),d*cos(t)] for t in a],c,steps=2,N=24)

def cord(points,radius,c,N=10):
    p=np.array(points)
    s=np.linspace(0,1,len(p))
    t=np.linspace(0,1,max(12,len(p)*4))
    q=PchipInterpolator(s,p)(t)
    def unit(v):return v/np.maximum(1e-9,np.linalg.norm(v,axis=-1,keepdims=True))
    direction=unit(np.gradient(q,axis=0))
    up=np.eye(3)[np.argmin(abs(direction).max(0))]
    a=unit(np.cross(direction,up))
    b=np.cross(direction,a)
    rad=np.interp(t,s,radius) if isinstance(radius,list) else np.full(len(q),radius)
    angle=np.arange(N)*2*pi/N
    grid(q[:,None,:]+rad[:,None,None]*(a[:,None,:]*np.cos(angle)[None,:,None]+b[:,None,:]*np.sin(angle)[None,:,None]),c)

def save(name, *, fitted=False):
    verts,indices,colors=[],[],[]
    start=0
    for v,f,c in parts:
        verts.append(v)
        colors.append(c)
        indices.append(f+start)
        start+=len(v)
    p=np.vstack(verts)
    if not fitted and name!='person':
        fit(p,name)
    faces=np.vstack(indices)
    a,b,c=p[faces].transpose(1,0,2)
    normals=np.cross(b-a,c-a)
    n=np.zeros_like(p)
    for idx in faces.T: np.add.at(n,idx,normals)
    n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9)
    buf=bytearray()
    views,accessors=[],[]
    for data,fmt in [(p,'VEC3'),(n,'VEC3'),(np.vstack(colors),'VEC3'),(faces.flatten(),'SCALAR')]:
        binary=data.astype('<u4' if fmt=='SCALAR' else '<f4').tobytes()
        views.append(dict(buffer=0,byteOffset=len(buf),byteLength=len(binary)))
        acc=dict(bufferView=len(accessors),componentType=5125 if fmt=='SCALAR' else 5126,count=len(data),type=fmt)
        if len(accessors)==0:acc.update(min=data.min(0).tolist(),max=data.max(0).tolist())
        accessors.append(acc)
        buf.extend(binary)
    model=dict(asset=dict(version='2.0'),scene=0,scenes=[dict(nodes=[0])],nodes=[dict(mesh=0,name=name)],
      meshes=[dict(primitives=[dict(attributes=dict(POSITION=0,NORMAL=1,COLOR_0=2),indices=3,material=0)])],
      materials=[dict(doubleSided=True,pbrMetallicRoughness=dict(metallicFactor=0,roughnessFactor=.98))],
      accessors=accessors,bufferViews=views,buffers=[dict(byteLength=len(buf))])
    js=json.dumps(model,separators=(',',':')).encode()
    js+=b' '*(-len(js)%4)
    target=Path('models')/role
    target.mkdir(exist_ok=True,parents=True)
    (target/(name+'.glb')).write_bytes(struct.pack('<4sIIII',b'glTF',2,28+len(js)+len(buf),len(js),0x4e4f534a)+js+struct.pack('<II',len(buf),0x004e4942)+buf)
    parts.clear()

def fit(p,name):
    # Common rest pose. Refit every item at shoulder, wrist, waist, knee and ankle.
    x,y,z=p.T
    x*=sx
    z*=.8
    if name in ('feet','trainer','boot','loafer'):
        if not male and name!='feet':
            x-=np.sign(x)*.125
        return
    if name in ('watch','bag'):
        y+=.67
    y[:]=PchipInterpolator([-8.04,-7.31,-5.37,-4.04,-1.62,-1.08,.09,1.035,2.48,3.82,4.3,4.52,4.77],
          [-8.04,-7.31,-5.14,-3.53,-1.083,-.447,.43,1.665,2.979,4.236,4.673,4.795,4.993])(y)
    if name in ('straight','denim','wide','dress','base_bottom'):
        if not male and name!='base_bottom':
            x-=np.sign(x)*.121*np.clip((-y-.9)/2.33,0,1)
        return
    if name not in ('watch','bag'):return
    # Bring the cuffs to the reconstructed hands.
    strength=np.ones_like(x)
    y-=strength*(.297 if male else .111)
    z-=strength*.136
    z-=.012


def locks():
    # A swept oval cross-section lets each lock narrow towards its tip.
    def ribbon(path,width,thickness,shade,twist=0):
        keys=np.linspace(0,1,len(path))
        t=np.linspace(0,1,25)
        p=CubicSpline(keys,path)(t)
        tangent=np.gradient(p,axis=0)
        def unit(a):return a/np.maximum(1e-6,np.linalg.norm(a,axis=-1,keepdims=True))
        tangent=unit(tangent)
        side=unit(np.cross(tangent,[0,0,1]))
        normal=np.cross(side,tangent)
        a=np.arange(14)*2*pi/14
        b=twist*t[:,None]
        w=np.interp(t,keys,width)[:,None]
        u=np.cos(a)*w
        v=np.sin(a)*w*thickness
        surface=p[:,None,:]+side[:,None,:]*(u*np.cos(b)-v*np.sin(b))[:,:,None]+normal[:,None,:]*(u*np.sin(b)+v*np.cos(b))[:,:,None]
        col=rgb(shade)*(.935+.125*np.sin(5*a+1.5*b)+.124*bell((t[:,None]-.45)/.16))[:,:,None]
        grid(surface[:,::-1],col[:,::-1].reshape(-1,3))
    a=np.arange(192)[None,:]*2*pi/192
    c=np.cos(a)
    u=np.linspace(0,1,49)[:,None]
    line=np.interp(c,[-1,-.43,-.13,.08,.325,.66,.92,1],
                   [5.435 if male else 5.474,5.69,6.024,6.057,5.945,6.221,6.443,6.779])
    start=np.arcsin((line-6.236)/1.014)
    f=start+(pi/2-start-.0001)*u
    flow=a*14+2.1*np.sin(f*1.8)
    amp=(.027 if male else .007)*np.sin(flow)+.006*np.sin(2.7*flow)
    w=(.819 if male else .798)+amp
    x=np.sin(a)*np.cos(f)*w
    z=-.014+np.cos(f)*c*(.951+amp)
    y=6.236+1.014*np.sin(f)
    # Tuck the hairline into the underlying forehead, temples and nape.
    tuck=1-np.clip(u/.16,0,1)
    x*=1-.188*tuck*tuck
    z*=1-(.195+.275*np.maximum(-c,0))*tuck*tuck
    hue=.9+.164*np.cos(flow)+.091*np.sin(flow*3)+.118*np.cos(7*flow)+.103*np.cos(f*6)
    grid(np.stack([x,y,z],2),(rgb('442920' if male else '513024')*hue[:,:,None]).reshape(-1,3))
    if male:
        for s in [-1,1]:
            for i in range(7):
                z=.265-.09*i
                tip=6.134+.225*(.5+.5*cos(2*i+.8*s))
                ribbon([[s*.5,6.85,z*.49],[s*.694,6.597,z*.79],
                        [s*.75,6.474,z],[s*(.816+.068*sin(i)),tip,z-.055]],
                       [.053,.075,.057,.001],.73,'39231c')
        return
    tones=['492c20','512f23','3d251c','553124','47291e']
    for s in [-1,1]:
        for j in range(3):
            ribbon([[s*.548,6.55,.605],[s*(.64+.018*j),6.19,.395],
                    [s*(.65+.014*j),5.906,.32],[s*(.607+.019*j),5.668,.252],
                    [s*(.649+.013*j),5.34+.072*j,.17]],
                    [.032,.027,.017,.01,.001],.78,tones[j])

    for j in range(23):
        a=2*pi*j/23
        u,v=cos(a),sin(a)
        ribbon([[u*.104,5.813,-.449+v*.07],[u*.168,5.522,-.759+v*.111],
                [u*.323,5.214,-.995+v*.185],[u*.421+.066,4.745,-1.117+v*.261],
                [u*.343-.045,4.212,-1.065+v*.217],[u*.319-.082,3.814,-1.188+v*.183],
                [u*.246+.072,3.34,-1.153+v*.168],[u*.14+.084,3.018,-1.095+v*.094],
                [u*.143-.029,2.805+.145*sin(6*a),-1.176+v*.08]],
               [.065,.076,.118,.121,.119,.106,.086,.063,.002],.89,tones[j%5],1.43)
    for j in range(18):
        a=2*pi*j/18
        ell(.218*cos(a),5.467+.121*sin(a),-.792-.157*sin(a),.089,.076,.079,'38241b')

def person():
    fig=Figure(male)
    mesh(*fig.sculpt(rgb,skin))
    locks()
    crown=max(np.max(v[:,1]) for v,_,_ in parts)
    assert abs((crown-FLOOR)/(crown-CHIN)-7.5)<.025
    save('person')

def foundation():
    white='fffefd'
    seam='ede7e2'
    if male:
        loft([[-.22,0,.064,1.67,1.05],[-.17,0,.063,1.686,1.053],[.95,0,.05,1.536,.949],
              [1.68,0,.05,1.48,.866],[2.80,0,.08,1.615,.953],[3.56,0,.07,1.72,.914],
              [3.95,0,.065,1.786,.745],[4.17,0,.06,1.565,.596],[4.40,0,.04,.953,.498],
              [4.49,0,.03,.52,.465]],white,.011,84)
        loft([[4.379,0,.035,.825,.521],[4.404,0,.035,.815,.527],[4.52,0,.035,.48,.465]],'faf8f6',steps=7)
        loft([[-.185,0,.063,1.695,1.061],[-.155,0,.063,1.695,1.061]],seam,steps=3)
    else:
        torso=[[.84,0,.048,1.15,.781],[1.2,0,.042,1.121,.762],[1.63,0,.064,1.126,.76],
            [2.08,0,.057,1.199,.776],[2.67,0,.135,1.314,.885],[3.045,0,.154,1.38,.924],
            [3.62,0,.10,1.402,.769],[3.954,0,.061,1.491,.62],[4.101,0,.03,1.403,.527],
            [4.27,0,.023,.959,.465],[4.43,0,.021,.472,.454]]
        # Shape the top edge in geometry, so no skin color is baked into the garment.
        loft(torso[:6]+[[3.61,0,.1,1.372,.799]],white,.006,66,112)
        parts.pop()
        cloth=parts[-2][0]
        angle=np.tile(np.arange(112)*2*pi/112,len(cloth)//112)
        opening=np.where(np.cos(angle)>0,3.012,2.718)+.49*np.sin(angle)**2-.769*np.sin(angle)**10
        cloth[:,1]+=(opening-3.61)*np.clip((cloth[:,1]-1.83)/1.78,0,1)**1.45
        cloth[:,2]*=1+.106*np.clip((cloth[:,1]-2)/.8,0,1)
        edge=cloth[-112:].copy()
        grid(np.stack([edge*[1.006,1,1.009]-[0,.043,0],edge*[1.006,1,1.009]]),seam)
        for s in [-1,1]:
            cord([[s*.9,3.05,.85],[s*.95,3.43,.78],[s*.972,3.95,.535],[s*.954,4.215,.29],
                  [s*.93,4.322,.018],[s*.925,4.21,-.285],[s*.914,3.94,-.464],[s*.9,3.3,-.555],[s*.9,2.828,-.602]],.079,white)
    if male:
        for s in [-1,1]:
            loft([[2.42,s*1.737,.032,.465,.541],[2.5,s*1.751,.037,.464,.546],[3.24,s*1.708,.046,.461,.588],
                  [3.749,s*1.704,.043,.466,.571],[4.019,s*1.589,.05,.364,.461],
                  [4.16,s*1.461,.05,.224,.302],[4.219,s*1.329,.042,.131,.17]],white,.012,41)
            loft([[2.465,s*1.748,.03,.476,.55],[2.488,s*1.752,.03,.476,.55]],seam,steps=3)
    save('base_top')

def base_trousers():
    if male:
        pants('base_bottom','dcdad8')
        return
    for s in [-1,1]:
        loft([[-1.086,s*.768,.021,.755,.861],[-1.041,s*.77,.024,.768,.871],
              [-.59,s*.777,.035,.812,.914],[.125,s*.753,.049,.773,.822],
              [1.,s*.57,.03,.585,.787]],'fdfaf7',.005,58,64)
        leg=parts[-3][0]
        theta=np.tile(np.arange(64)*2*pi/64,len(leg)//64)
        blend=np.clip((leg[:,1]+.982)/.864,0,1)
        blend=blend*blend*(3-2*blend)
        f=(1+s*np.sin(theta))*.5
        w,d=PchipInterpolator([ -1.09,-.63,-.264,.22,.84,1.01 ],
                    [[1.535,.963],[1.592,1.029],[1.575,1.02],[1.514,.966],[1.23,.835],[1.183,.819]])(leg[:,1]).T
        leg[:,0]=leg[:,0]*(1-blend)+blend*s*w*f
        leg[:,2]=leg[:,2]*(1-blend)+blend*(.037+np.sign(np.cos(theta))*d*np.sqrt(1-f*f))
        # Shape the leg openings and roll the hems slightly outwards.
        leg[:,1]+=.139*(f-.5)*np.clip((-leg[:,1]-.52)/.49,0,1)
        parts.pop()
        rim=leg[:64].copy()
        rim[:,0]=s*.77+(rim[:,0]-s*.77)*1.009
        rim[:,2]*=1.011
        grid(np.stack([rim,rim+[0,.048,0]]),'f0eae3')
        cord([[s*.891,.78,.665],[s*1.012,.619,.64],[s*1.22,.425,.51],[s*1.402,.328,.348]],.018,'e3d9cd')
        cord([[s*.645,.737,.803],[s*.612,.87,.764],[s*.604,1.038,.762]],.042,'f4ede5')
        cord([[s*.464,.315,-.892],[s*.48,-.215,-.937],[s*.807,-.319,-.854],
              [s*1.117,-.138,-.704],[s*1.018,.309,-.653],[s*.464,.315,-.892]],.013,'eae0d5')
    loft([[.78,0,.04,1.278,.871],[.811,0,.04,1.264,.879],[1.012,0,.04,1.188,.835],[1.035,0,.04,1.171,.817]],'fcf9f5',steps=6)
    ell(0,.908,.914,.068,.071,.031,'c5a384')
    cord([[.11,.77,.914],[.11,.307,1.01],[.097,.124,1.036],[0,.077,1.048]],.011,'e9ded3')
    save('base_bottom')

def footwear():
    for s in [-1,1]:
        x=(.87 if male else .72)*s
        h=-7.91 if male else -7.787
        loft([[-8.04,x,.525,.398,1.164],[-8.006,x,.524,.468,1.232],
              [h-.028,x,.526,.472,1.234],[h,x,.527,.466,1.211]],'fdfaf6',steps=9,exp=.679)
        loft([[h-.011,x,.526,.465,1.217],[h+.025,x,.526,.459,1.199],
              [h+.155,x,.527,.452,1.176],[h+.241,x,.483,.443,1.106],
              [h+.326,x,.301,.413,.902],[h+.49,x,.116,.379,.694],
              [h+.594,x,.044,.358,.567],[h+.629,x,.028,.348,.524]],'ffffff',steps=25,exp=.775)
        loft([[h+.608,x,.032,.355,.549],[h+.647,x,.034,.35,.532]],'f4efea',steps=3)
        if not male:
            for j in range(5):
                y=h+.566-j*.063
                z=.703+j*.144
                cord([[x-.206,y-.083,z-.027],[x,y,z],[x+.206,y-.083,z-.027]],.024,'f4f0eb')
    save('feet')

def pants(item,c):
    flare={'base_bottom':.144,'straight':.26,'denim':.215,'wide':.39,'dress':.20}[item]
    # Smoothly blended hips with two separate legs
    tight=item=='base_bottom'
    for s in [-1,1]:
        d=.26+flare
        x=s*.87
        loft([[-7.31,x,.088,d,.316+flare],[-7.23,x,.089,d+.018,.34+flare],[-6.85,x,.062,d+.035,.38+flare*.84],[-6.18,s*.87,.01,.426+flare*.64,.482+flare*.78],[-5.37,s*.86,.07,.485+flare*.47,.548+flare*.51],[-4.5,s*.82,.158,.45+flare*.57,.494+flare*.6],[-4.04,s*.798,.202,.467+flare*.58,.521+flare*.56],[-3.51,s*.795,.143,.54+flare*.42,.585+flare*.42],[-2.66,s*.79,.116,.636+flare*.3,.676+flare*.23],[-1.62,s*.792,.075,.75+flare*.11,.788+flare*.1],[-1.15,s*.793,.036,.805,.847],[-.72,s*.779,.029,.821,.879],[-.3,s*.753,.041,.811,.825],[.19,s*.68,.072,.716,.739]],c,.012 if tight else .026,98,48)
        # Shape the two panels into a continuous waistband and taper the inner seam.
        leg=parts[-3][0]
        blend=np.clip((leg[:,1]+1.68)/1.15,0,1)
        blend=blend*blend*(3-2*blend)
        theta=np.tile(np.arange(48)*2*pi/48,len(leg)//48)
        factor=(1+s*np.sin(theta))*.5
        radius=np.interp(leg[:,1],[-1.68,-.77,-.35,.19],[1.55,1.64,1.618,1.49])
        leg[:,0]=leg[:,0]*(1-blend)+blend*s*radius*factor
        depth=np.interp(leg[:,1],[-1.68,-.77,-.35,.19],[.86,1,.96,.932])
        leg[:,2]=leg[:,2]*(1-blend)+blend*(.065+np.sign(np.cos(theta))*depth*np.sqrt(1-factor**2))
        leg[:,1]+=np.clip((leg[:,1]+.44)/.63,0,1)*.061
        leg[leg[:,1]>.13,0]*=.978
        leg[leg[:,1]>.13,2]*=.977
        parts.pop()
        if not tight:
            cord([[x+s*.015,-7.25,.43+flare],[s*.85,-5.5,.619+flare*.54],[s*.79,-4.1,.745+flare*.57],[s*.79,-2.6,.81+flare*.25],[s*.79,-1.39,.916]],.011,c)
    if tight:
        for v,_,_ in parts:
            v[:,1]-=.12*np.clip((-v[:,1]-6)/1.25,0,1)
    save(item)

if __name__ == '__main__':
    from wardrobe import generate
    for role in ['female','male']:
        male=role=='male'
        skin='f8cdb6' if male else 'ffdac3'
        sx=.887 if male else .85
        hand=1.67/sx if male else 1.78/sx
        person()
        foundation()
        base_trousers()
        footwear()
    generate()
