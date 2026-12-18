"""Details fitted to the existing men's garment blocks. No avatar generation."""
import numpy as np
import models as m

TRIM = {
    'm_oxford':'94adc4', 'm_halfzip':'b69f7c', 'm_jacket':'293747', 'm_polo':'2d4a40',
    'm_cargo':'555940', 'm_chinos':'947456', 'm_denim':'253c53', 'm_suit':'363942',
}

def follow(mesh):
    """Project trims onto the cloth, including its existing folds and taper."""
    # The first quarter of each ring runs from centre front to the right seam.
    n=mesh.shape[1]//4
    face=np.concatenate((mesh[:,-n:],mesh[:,:n+1]),axis=1)
    def point(x,y,offset=1):
        j=np.searchsorted(face[:,n,1],y)
        j=np.clip(j,1,len(face)-1)
        rows=face[j-1:j+1]
        depths=[np.interp(x,row[:,0],row[:,2]) for row in rows]
        return [x,y,float(np.interp(y,rows[:,n,1],depths))+offset]
    return point

def panel(at,bands,color,offset=1.4):
    # Each horizontal band gives the height and both edges of a sewn panel.
    samples=13
    vertices=[]
    faces=[]
    for y,left,right in bands:
        start=len(vertices)
        for x in np.linspace(left,right,samples):
            vertices.append(at(x,y,offset))
        if start:
            for j in range(start,start+samples-1):
                faces.append([j-samples,j-samples+1,j+1,j])
    m.mesh(vertices,faces,color)

def shirt_details(item,torso,hem,pipe,surface):
    at=follow(torso)
    trim=TRIM[item]
    oxford=item=='m_oxford'
    jacket=item=='m_jacket'
    half=item=='m_halfzip'
    polo=item=='m_polo'
    contrast='eadfc4' if polo else 'c1d4e5' if oxford else '506175'
    if half:
        surface([[236,0,-2,31,27],[242,0,-2,33,29],[257,0,-2,47,34]],trim,count=12)
        surface([[235,0,-2,32,28],[239,0,-2,33,29]],'3c5064',count=4)
    else:
        # Folded collar leaves rise from the neckline and rest on the chest.
        def collar(x,y,offset):
            point=at(x,y,offset)
            # Clear the thick rib at the neckline and roll down to the shirt.
            roll=np.interp(y,[241,247,255,264,276],[17,25,30,35,0])
            point[2]=max(point[2],roll-.006*x*x+offset)
            return point
        for sign in (-1,1):
            bands=[(241,21,29),(247,11,34),(255,5,40),(264,2,43),(276,14,39),(289,31,34)]
            if jacket:
                bands=[(242,21,29),(249,9,36),(261,1,46),(276,14,49),(298,40,42)]
            panel(collar,[(y,min(sign*a,sign*b),max(sign*a,sign*b)) for y,a,b in bands],contrast,3.4)
            pipe([collar(sign*x,y,4) for y,x,_ in bands],.95,trim)
            if oxford:
                m.ell(*at(sign*31,282,4.8),1.9,1.9,1,'f2f2ec')
    stop=346 if half else 331 if polo else hem-2
    levels=np.linspace(248,stop,int((stop-248)/4))
    if half or jacket:
        panel(at,[(y,-5,5) for y in levels], '273342',1.6)
        pipe([at(0,y,3.2) for y in levels],1.3,'bac0c2')
        m.ell(*at(0,265,5),3.6,6,2,'a2a8a8')
        pipe([at(0,267,6),at(0,282,5)],2.1,'262c34')
    else:
        for sign in (-1,1):
            pipe([at(sign*6,y,1) for y in levels],.73,trim)
        for y in np.linspace(277,stop-12,2 if polo else 7):
            m.ell(*at(0,y,1.7),3.2,3.2,1.6,'ebeadf')
            m.ell(*at(0,y,3.2),.9,.9,.35,trim)
    if jacket or oxford:
        for sign in ([-1,1] if jacket else [1]):
            a,b=sorted([sign*23,sign*62])
            y=307 if jacket else 309
            patch='40536b' if jacket else 'a0bad2'
            panel(at,[(y+i,a,b) for i in range(0,43,3)]+[(y+49,(a+b)/2-2,(a+b)/2+2)],patch,1.7)
            pipe([at(x,h,2.4) for x,h in [(a,y),(a,y+42),((a+b)/2,y+49),(b,y+42),(b,y)]],.72,trim)
            if jacket:
                panel(at,[(y-2,a-1,b+1),(y+12,a-1,b+1),(y+18,(a+b)/2-1,(a+b)/2+1)],'293849',3.5)
                m.ell(*at((a+b)/2,y+10,4.6),2.5,2.5,1.3,'a9aab0')
                pipe([at(sign*(45+i*.41),426+i,1.5) for i in range(0,52,4)],2.4,trim)
            else:
                pipe([at(x,y+2,2.6) for x in np.linspace(a,b,9)],.8,trim)

def trouser_details(item,sign,leg,color,pipe,surface):
    trim=TRIM[item]
    at=follow(leg)
    if item=='m_suit':
        pipe([at(sign*39,y,.55) for y in range(567,927,6)],.68,'585d66')
    elif item=='m_cargo':
        # Side bellows pockets, welt and a stitched flap on each thigh.
        cx=sign*69
        def square(p,a,c):
            for axis,center in [(0,cx),(2,0)]:
                v=p[:,:,axis]-center
                p[:,:,axis]=v*(1.42-.42*abs(np.sin(a) if axis==0 else np.cos(a)))+center
            return c
        surface([[598,cx,0,10,25],[606,cx,0,13,29],[663,cx,0,12,28],
                 [670,cx,0,8,25]],color,square,22,48)
        surface([[595,cx,0,13,30],[600,cx,0,15,31],[615,cx,0,15,31],
                 [618,cx,0,13,30]],trim,square,10,48)
        for z in (-17,17):
            m.ell(sign*84,607,z,1.5,2.6,2.6,'aaab98')
    else:
        y=912 if item=='m_denim' else 920
        edge='637b91' if item=='m_denim' else 'a78762'
        width=32 if item=='m_denim' else 29
        surface([[y,sign*39,-4,width,width+3],[932,sign*39,-3,width,width+3]],edge,count=7)

def shoe_details(item,x,sign,floor,pipe,shoe):
    runner=item=='m_runner'
    derby=item=='m_derby'
    lace='eae9e6' if runner else '151315' if derby else '523624'
    welt='e9e7de' if runner else '58453a' if derby else 'c79d71'
    h=15 if runner else 10
    shoe([[-h-1,17,26,61],[-h+3,17,26.5,61.5]],welt)
    if runner:
        shoe([[-59,-4,19,20],[-54,-4,19.7,21]],'34485c')
        for s in [-1,1]:
            for j in range(2):
                pipe([[x+s*22,floor-37,8+j*12],[x+s*25,floor-21,21+j*12]],3.1,'384e69')
        pipe([[x-14,floor-24,71],[x,floor-27,75],[x+14,floor-24,71]],2.4,'6d8198')
    if derby:
        pipe([[x-18,floor-21,62],[x-11,floor-29,69],[x,floor-30,72],
              [x+11,floor-29,69],[x+18,floor-21,62]],1,'514549')
    for i in range(4 if derby or runner else 2):
        y=floor-44+i*4
        z=33+i*10
        for s in [-1,1]:
            m.ell(x+s*11,y+1,z-4,2,2,2,'918775')
        pipe([[x-11,y+1,z-3],[x,y,z+3],[x+11,y+1,z-3]],1.15,lace)

def accessory(item,c,x,wrist,pipe,surface):
    if item=='m_workbag':
        y=wrist+82
        cx=x+17
        def briefcase(p,a,col):
            for axis,k in [(0,cx),(2,18)]:
                factor=np.sin(a) if axis==0 else np.cos(a)
                p[:,:,axis]=k+(p[:,:,axis]-k)*np.maximum(abs(factor),1e-6)**(-.58)
            return col
        surface([[y,cx,18,15,58],[y+5,cx,18,18,64],[y+74,cx,18,18,64],
                 [y+79,cx,18,15,58]],c,briefcase,24,80)
        surface([[y+1,cx,18,16,60],[y+5,cx,18,19,65],[y+25,cx,18,19,65],
                 [y+28,cx,18,18,63]],'704330',briefcase,12,80)
        for s in [-1,1]:
            pipe([[cx+s*12,y+5,-12],[x+s*5,y-32,-2],[x+s*5,y-36,18],
                  [x+s*5,y-32,38],[cx+s*12,y+5,48]],3.5,'503224')
            for z in [-12,48]:
                m.ell(cx+s*13,y+5,z,4,4,4,'b99665')
            m.ell(cx+s*20,y+28,18,2,6,11,'b89760')
    else:
        steel=item=='m_watch'
        y=wrist-10
        surface([[y-9,-x,17,18,21],[y+7,-x,17,18,21]],c,count=6)
        if steel:
            for j in range(-8,7,4):
                surface([[y+j,-x,17,18.5,21.4],[y+j+1,-x,17,18.5,21.4]],'66707b',count=2)
            m.ell(-x,y,38,13,13,4,'c7cdd1')
            m.ell(-x,y,41,11,11,2,'1f303e')
            for a in np.arange(12)*np.pi/6:
                pipe([[-x+r*np.sin(a),y+r*np.cos(a),43] for r in [8,9.8]],.36,'e1ded3')
            for dx,dy in [(-5,-3),(3,-7)]:
                pipe([[-x,y,43.5],[-x+dx,y+dy,43.5]],.55,'f4f1e9')
            m.ell(-x,y,44,1,1,.5,'deb16e')
        else:
            m.ell(-x,y,38,13,8,4,'181d20')
            pipe([[-x-7,y,42],[-x-4,y,42],[-x-2,y-4,42],
                  [-x+1,y+3,42],[-x+3,y,42],[-x+7,y,42]],.65,'9abca9')
