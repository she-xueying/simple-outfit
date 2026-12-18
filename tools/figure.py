"""Generate a continuous clothed-avatar foundation in world coordinates.
All distances use the same coordinate system as the garment fitting guides.
The face, neck, hands and limbs have a single shared indexed skin surface.
"""
from pathlib import Path
import os
import numpy as np
from scipy.interpolate import PchipInterpolator, CubicSpline
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from math import pi

os.environ.setdefault("SKIMAGE_DATADIR",str(Path(".tools/scikit-image").resolve()))
from skimage.measure import marching_cubes

CROWN=7.25
FLOOR=-8.04
CHIN=CROWN-(CROWN-FLOOR)/7.5

def smooth_min(a,b,r):
    return np.minimum(a,b)-np.maximum(0,r-np.abs(a-b))**2/(4*r)

def section(rows):
    data=np.asarray(rows)
    return PchipInterpolator(data[:,0],data[:,1:])

def bell(a):
    return np.exp(-a*a)

def tint(c, tone, strength):
    return c+(tone-c)*np.clip(strength,0,1)[...,None]

def axis(rows):
    out=[]
    for (lo,step),(hi,_) in zip(rows,rows[1:]):
        out.extend(np.linspace(lo,hi,round((hi-lo)/step),endpoint=False))
    return np.array(out+[rows[-1][0]],dtype='f')

class Figure:
    def __init__(self,male):
        self.male=male
        self.eye=.256 if male else .265
        self.eye_y=6.041 if male else 6.056
        self.mouth=5.559 if male else 5.574
        self.wrist=1.67 if male else 1.78
        self.level=.14 if male else .34
        self.cheek=.626 if male else .648
        self.face=section([
            [CHIN,.032,.629,.046],[5.242,.144,.620,.154],[5.317,.264,.523,.281],
            [5.43,.381 if male else .368,.373,.445],[5.57,.485,.244,.593],
            [5.785,.585,.137,.699],[5.964,self.cheek,.096,.705],
            [6.135,.654,.075,.722],[6.33,.679,.056,.75],
            [6.58,.636,.04,.717],[6.835,.533,.018,.589],
            [7.043,.318,.01,.322],[7.12,.015,0,.014]])
        self.torso=section([
            [-.19,.52,0,.375],[.17,1.038,.016,.565],[.71,1.167,.013,.635],
            [1.25,1.03,.032,.596],[1.84,.875,.054,.518],[2.12,.88,.063,.52],
            [2.66,.961,.066,.565],[3.13,1.026,.112,.637],
            [3.51,1.061,.124,.666],[3.84,1.094,.088,.577],
            [4.18,1.166,.045,.482],[4.45,1.217,.015,.424],
            [4.593,1.093,.012,.39],[4.673,.765,.012,.355],
            [4.76,.451,.021,.323],[4.875,.356,.051,.309],
            [5.086,.316,.10,.317],[5.34,.326,.157,.344],
            [5.54,.402,.153,.385],[5.76,.36,.145,.41]])
        self.arm=section([
            [-.08,self.wrist,.206,.119,.18],[0,self.wrist,.195,.145,.204],
            [.26,self.wrist-.036,.15,.16,.199],[.905,self.wrist-.16,.06,.214,.266],
            [1.393,self.wrist-.236,.006,.248,.285],
            [1.744,self.wrist-.284,-.017,.221,.259],
            [2.143,self.wrist-.323,-.028,.209,.258],
            [2.624,1.334,.001,.247,.29],[3.35,1.247,.026,.277,.31],
            [3.828,1.211,.038,.283,.32],[4.104,1.178,.031,.3,.346],
            [4.29,1.14,.022,.292,.326],[4.446,1.089,.019,.235,.273],
            [4.557,1.05,.015,.106,.115],[4.575,1.033,.015,.02,.024]])
        self.leg=section([
            [-7.61,.61,.034,.149,.18],[-7.156,.608,.014,.19,.23],
            [-6.78,.606,.007,.178,.213],[-6.31,.602,-.025,.2,.242],
            [-5.82,.596,-.07,.259,.315],[-5.16,.573,-.092,.342,.406],
            [-4.702,.56,-.082,.36,.405],[-4.303,.545,-.026,.334,.357],
            [-3.751,.521,.091,.303,.336],[-3.496,.516,.127,.323,.36],
            [-3.33,.514,.14,.331,.367],[-3.02,.526,.132,.352,.397],
            [-2.35,.57,.091,.43,.474],[-1.63,.609,.053,.505,.56],
            [-.724,.642,.02,.565,.624],[-.26,.644,.01,.57,.634],
            [.389,.579,.002,.604,.62],[.814,.48,0,.531,.541],[1.05,.407,0,.355,.395]])

    def relief(self,x,y):
        a=np.abs(x)
        m=self.male
        # Orbital recess, brow ridge, round cheeks, bridge, alae, chin and lip volumes.
        orbital=bell((a-self.eye)/.219)
        z=orbital*(.025*bell((y-6.211)/.072)-.045*bell((y-self.eye_y)/.112))
        z+=.049*bell((a-.348)/.194)*bell((y-5.868)/.172)
        z+=(.101 if m else .083)*bell(x/.085)*bell((y-5.951)/.238)
        z+=(.123 if m else .106)*bell(x/.078)*bell((y-5.805)/.077)
        z+=.050*bell((a-.075)/.046)*bell((y-5.769)/.045)
        z-=.018*bell(x/.065)*bell((y-5.7)/.042)
        z+=.023*bell(x/.194)*bell((y-self.mouth)/.102)
        z+=.017*bell(x/.182)*bell((y-5.329)/.085)
        return z

    def surface(self,x,y):
        w,c,d=np.moveaxis(self.face(y),-1,0)
        return c+d*np.sqrt(np.clip(1-(x/w)**2,0,1))+self.relief(x,y)

    def field(self):
        m=self.male
        # Fine sampling at lips, jaw and fingers. Coarser sampling on long smooth sections.
        xx=axis([(0,.025),(.52,.037),(1.45,.02),(2.06,.04),(2.22,0)])
        xx=np.r_[-xx[:0:-1],xx]
        yy=axis([(-7.78,.069),(-1.24,.03),(.55,.059),(3.98,.033),
                 (5.13,.015),(6.3,.035),(7.45,0)])
        zz=axis([(-1.1,.042),(-.155,.023),(.628,.023),(1.255,0)])
        x=np.abs(xx[:,None,None])
        z=zz[None,None,:]
        field=np.full((len(xx),len(yy),len(zz)),2,dtype='f')
        def region(lo,hi):
            k=(yy>=lo)&(yy<=hi)
            sl=slice(np.flatnonzero(k)[0],np.flatnonzero(k)[-1]+1)
            return field[:,sl,:],yy[None,sl,None]
        def oval(x,z,w,d):
            return (np.hypot(x/w,z/d)-1)*np.minimum(w,d)
        def join(a,b,r=.09):
            a[:]=smooth_min(a,b,r)
        def coords(fn,y):
            return np.moveaxis(fn(np.clip(y,fn.x[0],fn.x[-1])).astype('f'),-1,0)
        a,y=region(-7.76,1.18)
        cx,cz,w,d=coords(self.leg,y)
        if m:
            cx+=.13
            w*=1.012
        join(a,np.maximum(oval(x-cx,z-cz,w,d),np.maximum(-7.53-y,y-1)))
        a,y=region(-.47,5.98)
        w,c,d=coords(self.torso,y)
        if m:
            w*=np.interp(y,[-.5,1.6,3.44,4.46,4.85,5.5],[1.03,1.258,1.221,1.151,1.122,1.095]).astype('f')
            d*=1.047
        join(a,np.maximum(oval(x,z-c,w,d),np.maximum(-.178-y,y-5.71)),.178)
        a,y=region(0,4.73)
        u=y-self.level*np.clip((3.96-y)/3.5,0,1)
        cx,cz,w,d=coords(self.arm,u)
        if m:
            cx+=np.interp(y,[0,1.65,2.78,4.56],[0,.092,.181,.212]).astype('f')
            w*=1.124
            d*=1.113
        join(a,np.maximum(oval(x-cx,z-cz,w,d),np.maximum(-.073-u,u-4.576)),.135)
        a,y=region(-1.23,.611)
        u=y-self.level
        wrist=self.wrist
        palm=section([[-.699,-.02,.237,.064,.124],[-.581,.014,.23,.115,.223],
                      [-.39,.013,.233,.129,.252],[-.246,0,.23,.134,.232],
                      [-.061,0,.21,.135,.201],[.111,-.01,.181,.134,.176]])
        dx,cz,w,d=coords(palm,u)
        join(a,np.maximum(oval(x-wrist-dx,z-cz,w,d),np.maximum(-.685-u,u-.065)),.062)
        def capsule(start,end,r0,r1,k):
            dx,dy,dz=np.subtract(end,start)
            px,py,pz=x-wrist-start[0],u-start[1],z-start[2]
            t=np.clip((px*dx+py*dy+pz*dz)/(dx*dx+dy*dy+dz*dz),0,1)
            distance=np.sqrt((px-dx*t)**2+(py-dy*t)**2+(pz-dz*t)**2)
            join(a,distance-(r0+(r1-r0)*t),k)
        for i,length in enumerate([.942,1.039,1.108,1.056]):
            q=.057+.111*i
            base=(.022,-.533,q)
            mid=(-.014,-.79,q+.009)
            tip=(-.134+.021*abs(i-2),-length,q+.014)
            capsule(base,mid,.065,.055,.021)
            capsule(mid,tip,.055,.048,.011)
        capsule((-.06,-.239,.343),(-.148,-.448,.481),.091,.082,.054)
        capsule((-.148,-.448,.481),(-.176,-.633,.503),.082,.059,.027)
        a,y=region(5.015,7.33)
        w,c,d=coords(self.face,y)
        relief=self.relief(x,y)
        dz=z-c-relief*np.clip((z-c)*4,0,1)
        join(a,np.maximum(oval(x,dz,w,d),np.maximum(CHIN-y,y-7.12)),.103)
        # The pinna grows from the same skin, with a recessed concha.
        u=(y-5.917)/.183
        v=(z-.053+.022*u)/.117
        rad=(x-.631)/.113
        concha=.292*bell((u-.064)/.578)*bell((v-.386)/.476)
        join(a,(np.sqrt(rad*rad+u*u+v*v)-1+concha)*.112,.041)
        return field,(xx,yy,zz)

    def sculpt(self,rgb,skin):
        field,axes=self.field()
        v,f,_,_=marching_cubes(field,0,allow_degenerate=False)
        p=np.stack([np.interp(col,np.arange(len(axis)),axis) for col,axis in zip(v.T,axes)],1)
        # Enforce a single connected component before adding eyes and hair.
        graph=coo_matrix((np.ones(f.size),(f.ravel(),np.roll(f,1,axis=1).ravel())),shape=(len(p),len(p))).tocsr()
        count,labels=connected_components(graph,directed=False)
        if count!=1:
            raise ValueError(f'Detached skin islands: {np.bincount(labels)}')
        inv=1/np.asarray(graph.sum(axis=1))
        for strength in [.52,.44,.34]:
            p+=strength*((graph@p)*inv-p)
        x,y,z=p.T
        a=np.abs(x)
        col=np.broadcast_to(rgb(skin),p.shape)
        front=np.clip((z-.35)*4,0,1)
        col=tint(col,rgb('f08f7e'),.29*front*bell((a-.372)/.198)*bell((y-5.818)/.139))
        col=tint(col,rgb('d68573'),.32*front*bell((a-self.eye)/.203)*bell((y-6.109)/.127))
        col=tint(col,rgb('ec937b'),.29*front*bell(x/.126)*bell((y-5.77)/.073))
        col=tint(col,rgb('db8770'),.46*bell((a-.694)/.08)*bell((y-5.903)/.13)*bell((z-.089)/.088))
        col=tint(col,rgb('e8a58d'),.23*bell((y+3.46)/.31)+.21*bell((y-1.998)/.25)*(a>1.25))
        col=tint(col,rgb('d99278'),.33*bell((y-5.24)/.228)*bell(a/.5)*bell(z/.54))
        col=tint(col,rgb('e7ab96'),.19*bell((y-4.367-.115*a)/.054)*bell(a/.93)*front)
        print('Skin vertices',len(p),'components',count,flush=True)
        return p,f,col
