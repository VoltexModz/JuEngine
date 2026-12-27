"""Ju Lab starter art. All dimensions below are design pixels at 64px per cell."""
from pathlib import Path
import hashlib, math, struct, wave, json, random, argparse
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageChops
from math import sin,cos,pi

AA=3
def c(h):
    if isinstance(h,tuple):return h
    return tuple(bytes.fromhex(h.lstrip('#')))
def pos(a):return tuple(round(v*AA) for v in a)
def point(a):return [pos(p) for p in a]
def start(w=64,h=64):
    global im,d
    im=Image.new("RGBA",(w*AA,h*AA))
    d=ImageDraw.Draw(im)
def oval(b,col,out=None,w=1):
    d.ellipse(pos(b),c(col),outline=c(out) if out else None,width=max(1,round(w*AA)))
def box(b,r,col,out=None,w=1):
    d.rounded_rectangle(pos(b),int(r*AA),c(col),outline=c(out) if out else None,width=max(1,round(w*AA)))
def poly(ps,col,out=None,w=1):
    d.polygon(point(ps),fill=c(col))
    if out:line(ps+[ps[0]],out,w)
def line(ps,col,w=1):
    d.line(point(ps),fill=c(col),width=max(1,round(w*AA)),joint="curve")
def arc(b,a,z,col,w=1):d.arc(pos(b),a,z,c(col),width=round(w*AA))
def tint(a,b,k):
    return tuple(round(x+(y-x)*k)for x,y in zip(c(a),c(b)))
def shine(x,y,r,col='fffde1'):
    poly([(x-r,y),(x-r*.21,y-r*.21),(x,y-r*1.35),(x+r*.21,y-r*.21),(x+r,y),(x+r*.21,y+r*.21),(x,y+r*1.35),(x-r*.21,y+r*.21)],col)
def ball(x,y,r,s,hi,lo,rim="10142b",width=1.5):
    oval((x-r-width,y-s-width,x+r+width,y+s+width),rim)
    for i in range(25):
        f=i/26
        a=x-r*.29*f;b=y-s*.45*f
        oval((a-r*(1-f),b-s*(1-f),a+r*(1-f),b+s*(1-f)),tint(lo,hi,1-(1-f)**2))
def finish(shadow=False,scale=1):
    a=im
    if shadow:
        sh=Image.new('RGBA',a.size,(8,6,26,0));sh.putalpha(a.getchannel('A').filter(ImageFilter.GaussianBlur(2*AA)).point(lambda n:n*.69))
        u=Image.new('RGBA',a.size);u.alpha_composite(sh,(AA,AA*3));u.alpha_composite(a);a=u
    return a.resize((a.width*scale//AA,a.height*scale//AA),Image.Resampling.LANCZOS)
def export(group,key,ext):
    path={'sprite':'sprites','font':'sprites','music':'audio','sound':'audio','campaign':'campaigns'}[group]+'/'+key+'.'+ext
    mapping[group+'/'+key]=path
    return root/path
def sheet(name,n,rows,fn):
    atlas=Image.new('RGBA',(tile_px*n,tile_px*rows))
    for j in range(rows):
        for i in range(n):
            start();fn(i,j)
            atlas.alpha_composite(finish(name not in ('earth','metal','wall','glow','blast','gate','shield','floor'),tile_px//64),(i*tile_px,j*tile_px))
    atlas.save(export('sprite',name,'png'))
ink='11152d'; gold='ffc351'; mint='79fff1'
def bug(k,row,kind):
    # Rows 0..3 walk west/north/east/south, rows 4..7 attack or use an item.
    face=row%4; strike=sin(pi*k/7) if row>=4 else 0
    phase=2*pi*k/8
    hue,shade,edge=[('ff8756','911638','ffdc95'),('c2fc57','137054','f3ffd2'),('6becff','3745b2','dcfeff')][kind]
    y=34+sin(phase*2)*1.5-strike*3
    for side in (-1,1):
        for j in range(3):
            off=sin(phase+j*pi)*side*3
            a=32+side*14;b=y-9+j*10
            pts=[(a,b),(a+side*(8+strike*3),b+off-4),(a+side*11,b+off+2)]
            line(pts,ink,5);line(pts,'865681' if kind else 'dd8556',2)
            ball(a+side*11,b+off+2,2.4,2.8,edge,shade,ink,.8)
    ball(32,y,18,19,hue,shade,ink,2)
    arc((15,y-18,49,y+18),183,293,edge,2)
    for side in (-1,1):
        for j in (0,1):
            x=32+side*(8+j*3);b=y-8+9*j
            oval((x-3,b-3,x+3,b+3),shade)
            oval((x-1.6,b-2,x+1,b),edge)
    line([(32,y-17),(32,y+16)],shade,2)
    if kind==0:
        box((19,y-13,45,y-5),3,'0e4357',ink,1)
        box((24,y-12,40,y-9),1,mint)
    else:
        for i in range(3):
            line([(20,y-12+i*4),(32,y-8+i*4),(44,y-12+i*4)],shade,1.5)
    v=y+9+strike*3
    for side in (-1,1):
        x=32+side*9; end=x+side*(9+sin(phase)*2)
        line([(x,v+3),(end,v+6),(end+side*2,v+11)],ink,2)
        ball(end+side*2,v+11,1.9,1.9,'ffffff',edge,ink,.7)
        if kind:
            a=32+side*15
            poly([(a,v-6),(a+side*5,v+6),(a-side*(4-strike*4),v+14),(a-side*2,v+4)],edge,ink,1.4)
    ball(32,v,15,10,'435781','13142c',ink,1.4)
    if kind==0:
        box((18,v-6,46,v+5),5,'18a49e','0b273e',1)
        box((20,v-5,44,v-3),1,'83fff6')
    if kind==2:poly([(28,v+3),(32,v+12+strike*3),(36,v+3)],'adf7ff',ink,1.4)
    for side in (-1,1):
        x=32+side*7
        ball(x,v,4.7,5.1,'ffffff',('a7effa','ffe561','ffc598')[kind],ink,1)
        oval((x-1.8,v-1.5,x+2,v+3.6),ink)
        oval((x-1.6,v-1.2,x,v+.2),'ffffff')
        if kind:line([(x-side*5,v-2),(x+side*5,v-6)],ink,2)
    if kind==0:
        ball(32,v-8,3,3,'fff9ae',gold,'643243',1)
        shine(31,v-9,1.7)
    if strike>.3:arc((16,v-5,48,v+15),24,156,'fff5bd',1.8)
    if face!=3: im.paste(im.transpose([Image.Transpose.ROTATE_270,Image.Transpose.ROTATE_180,Image.Transpose.ROTATE_90][face]))
def tile(i,j,kind):
    r=random.Random(741*i+kind)
    if kind==0:
        # Clay strata share a palette across seams, with isolated ore flecks.
        for y in range(65):
            line([(0,y),(64,y)],tint('9d6243','734136',.24+.32*sin(.22*y+.4*i)),1.4)
        for k in range(120):
            x=r.uniform(-2,64);y=r.uniform(-2,64)
            a=r.uniform(.4,2.4)
            oval((x,y,x+a,y+a*.76),r.choice(['8a4734','723c32','b77648','d58c50']))
        for k in range(11):
            x=r.uniform(0,64);y=r.uniform(0,64);a=r.uniform(4,11)
            pts=[(x+cos(z*pi/4)*r.uniform(.72,1.13)*a,y+sin(z*pi/4)*r.uniform(.43,.73)*a) for z in range(8)]
            poly(pts,r.choice(['a56343','9b5838','905039','a25b35']),'814032',1)
            line(pts[4:7],'c88049',1.25)
            line(pts[1:4],'6b382e',1)
        if i in (0,3,7):
            x=r.randrange(12,48);y=r.randrange(12,50)
            for k in range(4):
                x+=r.randrange(-7,8);y+=r.randrange(-4,7)
                poly([(x-2,y),(x+2,y-2),(x+3,y),(x-1,y+2)],'e59243')
                line([(x-2,y),(x+2,y-2)],'ffcc66',1.1)
    else:
        box((-1,-1,65,65),0,'11152a')
        metal=kind==1
        for x,y,w,h in ([(1,1,62,62)] if metal else [(1,1,38,28),(41,1,22,29),(1,32,21,31),(24,32,39,31)]):
            box((x,y,x+w,y+h),5,'253055',ink)
            box((x+1,y+1,x+w-1,y+h-5),4,'8297b2' if metal else '687295')
            box((x+3,y+5,x+w-2,y+h-6),3,'405473' if metal else '414768')
            line([(x+5,y+2),(x+w-5,y+2)],'bacdd8',1.6)
            for _ in range(13):
                a=x+r.randint(4,w-9);b=y+r.randint(6,h-9);line([(a,b),(a+r.randrange(2,7),b-1)],'586887',.8)
            if not metal:line([(x+w*.6,y+h-5),(x+w*.51,y+17),(x+w*.67,y+11)],'282847',1.2)
        if metal:
            box((10,11,54,51),6,'1d2846','668da2',1.5)
            for x in range(17,48,8):line([(x,19),(x,43)],'101827',4);line([(x+2,19),(x+2,42)],'455572',1)
            for x in (7,57):
                for y in (7,55):ball(x,y,2.3,2.3,'dff3ea','384363',ink,.8)
            box((20,53,44,55),1,mint)
def prop(i,j,n):
    t=i*pi/4
    if n=='rock':
        ball(32,32,26,26,'afc2d2','283454',ink,2)
        arc((8,8,56,56),181,281,'eefcff',2.5)
        for a,b in ((17,32),(39,18),(42,41),(26,48)):
            oval((a,b,a+7,b+4),'8b9db6');oval((a,b-1,a+7,b+3),'465673')
        line([(10,39),(19,37),(24,43),(30,42)],'33435c',1.3)
        arc((8,8,56,56),21,111,'56678d',2)
        im.paste(im.rotate(-45*i,resample=Image.Resampling.BICUBIC))
    elif n=='gem':
        y=25+2*sin(t);x=32
        poly([(10,y),(21,y-13),(43,y-13),(54,y),(32,y+27)],'19bfb9',ink,2)
        poly([(13,y),(25,y),(32,y+23)],'078db0')
        poly([(25,y),(40,y),(32,y+24)],'76fff4')
        poly([(40,y),(51,y),(32,y+23)],'2461b7')
        poly([(20,y-10),(31,y-10),(25,y),(13,y)],'bffffa')
        poly([(31,y-11),(41,y-10),(40,y)],'47ecf3')
        line([(13,y),(51,y)],'e4ffff',1.7);shine(22+7*sin(t),y-6,4+2*sin(t));shine(46,y+6,3)
    elif n=='coin':
        ball(32,32,13+7*cos(t),22,'fff681','cd6729','633246',2)
        oval((24,16,40,47),'ee9931','ffe18a',2);shine(32,32,6);shine(39,14,3)
    elif n=='cola' or n=='spray':
        iscola=n=='cola';body='e43d48'if iscola else '1ca9a2'
        box((18,13,46,54),7,body,ink,2);box((22,16,25,51),1,'ff9c6e'if iscola else mint)
        for y in [13,50]:box((19,y,45,y+4),2,'d9eae8','455978',1)
        if not iscola:
            box((24,6,40,14),2,gold,ink);box((37,7,48,11),1,'b6c4cf',ink)
        poly([(19,33),(44,22),(44,31),(19,43)],'fff1cc')
        if iscola:poly([(34,24),(26,35),(32,34),(29,43),(39,30),(33,31)],'ffae23','ab3837',.8)
        else:ball(32,35,6,7,'72f8fc','1b7ba2')
        shine(40,18,2+sin(t))
    elif n in ('grenade','bomb'):
        if n=='bomb':
            ball(31,35,21,21,'545b7e','14132b')
            box((16,29,47,43),4,'1f2037','ff7053',1.4)
            for x in (20,29,38):box((x,33,x+4,39),.7,('ffc439'if i%3 else 'ff455b'))
            line([(30,14),(28,8),(39,6),(44,11)],'ffc557',3);shine(45,10,3+i%3)
        else:
            oval((31,6,46,19),ink,'dfd9b8',2)
            ball(32,36,17,20,'cddd55','39553d')
            for x in (25,34,41):line([(x,19),(x-2,51)],'304233',1.7)
            for y in (28,37,46):line([(17,y),(46,y)],'354531',2)
            box((23,13,39,19),2,'798c91',ink,1)
            line([(24,12),(43,14),(51,33)],ink,5);line([(24,12),(43,14),(51,33)],'c7dee5',3)
    elif n=='bio':
        for k in range(7):
            x=32+17*cos(k*.897+t*.19);y=32+17*sin(k*.897+t*.19)
            ball(x,y,10+sin(k+t)*2,10+cos(k+t)*2,'a6f879','17645b',ink,1.2)
        ball(32,32,15,14,'afff42','288250','235e46')
        for a,b in [(24,25),(37,37),(40,22)]:oval((a,b,a+5,b+4),'daffaf')
    elif n in ('gate','shield'):
        col=mint if n=='shield' else 'cd8eff'
        if n=='gate':ball(32,32,29,29,'2e3057','121329',ink)
        for a in range(3):
            arc((4+a*2,4+a*2,60-a*2,60-a*2),i*45+a*120,i*45+a*120+105,col,2)
            shine(32+25*cos(t+a*2.094),32+25*sin(t+a*2.094),2+a,col)
        if n=='gate':
            for z in range(3):arc((15+z*2,15+z*2,49-z*2,49-z*2),z*120-i*45,z*120+139-i*45,'68dffc',2.6)
            shine(32,32,6+sin(t)*2)
    elif n=='blast':
        u=i/7;r=random.Random(52)
        for k in range(13):
            a=k*2.4;h=(4+23*u)*r.uniform(.65,1.12)
            x=32+h*cos(a);y=32+h*sin(a)-u*4
            rad=1+11*(1-u)*r.uniform(.7,1.1)
            ball(x,y,rad,rad,'fff8ae' if i<5 else 'ffbd58','ff5438','a34339',.6)
        if i<6:shine(32,32,16-2*i)
    elif n=='exit':
        box((6,7,58,61),12,'334267',ink,2);box((13,13,51,60),8,'07182b','79dac8',2)
        line([(21,32),(43,32),(34,22)],mint,4);line([(43,32),(34,42)],mint,4)
        for k in range(3):box((21+8*k,10,26+8*k,12),1,mint if i%3==k else '319790')
    elif n=='food':
        ball(31,36,18,17,'ffbb52','d23846');line([(32,22),(35,10)],'845343',4)
        oval((33,11,48,18),'acdb53',ink);shine(23,28,3)
    elif n=='flare':shine(32,32,13+6*sin(t),gold);shine(32,32,7)
    else:
        ball(32,32,20,20,'efb0ff','8134b1');line([(32,43),(32,21),(23,29)],'ffe8fc',4);line([(32,21),(41,29)],'ffe8fc',4)
glyphs=[
'0E11131519110E','040C040404040E','0E11010204081F','1E01010E01011E','02060A121F0202','1F10101E01011E','0E10101E11110E','1F010204080808','0E11110E11110E','0E11110F01010E',
'0E11111F111111','1E11111E11111E','0F10101010100F','1E11111111111E','1F10101E10101F','1F10101E101010','0F10101711110F','1111111F111111','0E04040404040E','0702020202120C','11121418141211','1010101010101F','111B1515111111','11191915131311','0E11111111110E','1E11111E101010','0E11111115120D','1E11111E141211','0F10100E01011E','1F040404040404','1111111111110E','111111110A0A04','11111115151B11','11110A040A1111','11110A04040404','1F01020408101F']
def textglyph(char,x,y,q,clr,emboss=False):
    for j,b in enumerate(bytes.fromhex(glyphs['0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ'.index(char)])):
        for i in range(5):
            if not (b & (16>>i)):continue
            u=x+q*i;v=y+q*j
            box((u,v,u+q,v+q),q*.10,tint(clr,'ffaa41',j/8) if emboss else clr)
            if emboss:line([(u+1,v+1),(u+q-1,v+1)],'fff7b4',.8)
def grotto():
    # Three planes of basalt, luminous mineral veins and a foreground ledge.
    start(960,720)
    r=random.Random(7132)
    for y in range(720):
        line([(0,y),(960,y)],tint('091329','174c60',min(1,y/540)),1.6)
    def halo(x,y,radius,hue):
        for z in range(radius,0,-2):
            oval((x-z,y-z,x+z,y+z),tint('123049',hue,(1-z/radius)**1.5))
    halo(684,320,369,'82f7cd')
    for j in range(3):
        far=['194559','123549','0a2238'][j]
        for x in range(-65,1024,44):
            y=r.randrange(40,200)-j*52+abs(x-688)*.37
            w=r.randrange(36,123)
            tip=x+r.randint(-19,32)
            poly([(x-w,-2),(x+w,-2),(tip,y),(tip-9,y+8)],far)
            if j<2:
                poly([(x+w,-2),(tip,y),(tip-9,y+8),(x+18,-2)],['205266','193f54'][j])
            top=435+r.randrange(-110,130)+65*j
            poly([(x-w,720),(x-22,top+40),(x,top),(x+17,top+9),(x+w,720)],far)
            if j<2:poly([(x-22,top+40),(x,top),(x+17,top+9),(x-3,top+38),(x-39,720)],['285569','1d4357'][j])
    for y in range(518,720):
        line([(0,y),(960,y)],tint('1a5671','091b38',(y-518)/202),1.6)
    for _ in range(142):
        y=r.randrange(520,718);x=r.randrange(442,960)
        line([(x,y),(x+r.randrange(2,63),y)],r.choice(['136279','438891','19395a']),r.uniform(.4,1.8))
    def crystal(x,y,h,lean,palette):
        lo,mid,hi,tip=palette
        w=h*r.uniform(.09,.18)
        def p(a,b):return(x+a*w+lean*b,y-b*h)
        poly([p(-1,0),p(-1,.74),p(0,1),p(1,.77),p(1,0)],lo,'0a2545',2)
        poly([p(-1,.74),p(0,1),p(.18,.65),p(-.36,.06)],hi)
        poly([p(0,1),p(1,.77),p(.18,.65)],tip)
        poly([p(1,.77),p(.18,.65),p(-.36,.06),p(.88,.29)],mid)
        line([p(-.86,.75),p(0,1),p(.92,.77),p(.18,.65),p(-.14,.28)],hi,1.8)
        line([p(-.8,.74),p(-.8,.38)],tip,2)
        for k in range(3):
            z=r.uniform(.23,.61);line([p(.19,z),p(.72,z+.05)],hi,.8)
    ice=('0e3c66','028fad','5cf8dc','ecffe9')
    iris=('272761','6a55ce','c38aff','f8d8ff')
    for i in range(17):
        x=r.randrange(790,996);crystal(x,482,r.randint(72,235),r.randint(5,94),iris if i%3==0 else ice)
    for j in range(3):
        edge=[(460+i*41,456+68*j-42*sin(i*.238)+r.randrange(-12,10)) for i in range(15)]
        poly(edge+[(1010,740),(320,740)],['21495b','122f44','08192d'][j])
        for (x,y),(a,b) in zip(edge,edge[1:]):
            poly([(x,y),(a,b),(x+27,b+25),(x+20,y+r.randrange(42,105)),(x+3,y+22)],['1b394f','10263d','081526'][j])
            line([(x,y),(a,b)],['65ccbe','367181','234059'][j],3)
    for x,y in [(560,461),(856,449),(495,503),(929,550)]:
        for i in range(9):oval((x+r.uniform(-4,12)-i*9,y-r.randrange(6,19),x+25-i*9,y+1),r.choice(['265960','439981','56c599']))
    def fungus(x,y,h):
        w=h*.57
        line([(x,y),(x+w*.15,y-h*.33),(x,y-h*.67)],'5d4559',w*.42)
        line([(x-w*.1,y-2),(x,y-h*.34),(x-w*.09,y-h*.69)],'ffce92',w*.18)
        oval((x-w,y-h,x+w,y-h*.47),'692f57','261c3e',2)
        oval((x-w,y-h,x+w,y-h*.56),'ef5948')
        oval((x-w,y-h*.76,x+w,y-h*.49),'ffaf53')
        oval((x-w*.84,y-h*.7,x+w*.82,y-h*.52),'ffec90')
        for u,v in [(-.45,.15),(.3,.1),(.67,.22)]:oval((x+w*u-2,y-h+h*v-2,x+w*u+3,y-h+h*v+2),'fff1bd')
    for x,y,h in [(862,425,57),(899,436,38),(591,445,38),(630,650,55),(675,652,35)]:fungus(x,y,h)
    for x,y,h,a in [(918,707,191,-23),(939,702,141,42),(873,694,108,-38),(828,700,58,-28),(29,725,111,-26),(66,719,71,29)]:
        crystal(x,y,h,a,iris if x%2==0 else ice)
    for _ in range(180):
        x=r.randrange(8,951);y=r.randrange(64,672)
        if r.random()<.085:shine(x,y,r.randrange(2,6),'fff8af')
        else:oval((x,y,x+1.6,y+1.6),r.choice(['6bdbd1','fff7b2','5e8fac']))
    a=finish()
    # Reserve the left-hand side for the menu without flattening the artwork.
    mask=Image.new('L',a.size)
    dd=ImageDraw.Draw(mask)
    for x in range(960):dd.line((x,0,x,719),fill=int(210*max(0,min(1,(602-x)/258))))
    a=Image.composite(Image.new('RGBA',a.size,c('07142c')),a,mask)
    a.save(export('sprite','grotto','png'))
    for i,key in enumerate(['portrait','guard','scout']):
        start();bug([0,2,6][i],3,i)
        im.resize((264,264),Image.Resampling.LANCZOS).save(export('sprite',key,'png'))
    for key,color in [('aura','27eed6'),('ember','ffb634')]:
        size=128
        y,x=np.ogrid[-1:1:128j,-1:1:128j]
        a=Image.new('RGBA',(size,size),c(color))
        a.putalpha(Image.fromarray((126*np.maximum(0,1-np.sqrt(x*x+y*y))**2).astype('uint8')))
        a.save(export('sprite',key,'png'))


def branding():
    start(16*36,20)
    for i,k in enumerate('0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ'):textglyph(k,16*i+1,1,2.4,'fff5db')
    finish().save(export('font','display','png'))
    start(552,148)
    for j,clr in ((10,'10142d'),(6,'892f3d'),(2,'f27147'),(0,'fff6ac')):
        for k,x in zip('JULAB',[20,112,242,334,426]):textglyph(k,x,13+j,15,clr,j==0)
    line([(19,138),(500,138)],'44c9bb',2)
    for x,y,r in [(102,24,9),(222,62,12),(524,92,7),(391,8,6)]:shine(x,y,r,mint)
    finish().save(export('sprite','logo','png'))
    start(848,66);box((1,1,846,64),18,'0d1d35','43667c',1.8)
    box((8,8,230,57),12,'182f48')
    for x in [237,359,486,607,728]:line([(x,13),(x,51)],'35566e',1)
    box((34,1,130,3),1,mint)
    finish().save(export('sprite','hud','png'))
    start(960,600)
    for y in range(600):box((0,y,960,y+1),0,tint('081129','184056',y/600))
    r=random.Random(44)
    for x,y,col in [(205,220,'0b817c'),(804,380,'554487')]:
        for q in range(320,0,-3):oval((x-q,y-q,x+q,y+q),tint('101e39',col,(1-q/320)**2))
    for j in range(3):
        for x in range(-20,1010,44):
            y=r.randint(0,104)
            poly([(x,610),(x+18,510-y+42*j),(x+53,477-y+52*j),(x+100,610)],['193456','0d253e','071a31'][j])
            if j==2:poly([(x-15,0),(x+29,y),(x+48,0)],'081529')
    for j in range(178):
        x,y=r.randrange(960),r.randrange(600)
        if j%13==0:shine(x,y,2,'79cbbf')
        else:oval((x,y,x+1,y+1),'67a1a1')
    finish().save(export('sprite','cavern','png'))

def soundbank():
    # Original composition in a 16-second cycle. Wrap decays into the next period.
    fs=44100
    rng=np.random.default_rng(202607)
    def write(name,s,music=False):
        peak=max(.01,np.abs(s).max())
        pcm=np.rint(s/peak*(16600 if music else 27000)).astype('<i2')
        with wave.open(str(export('music' if music else 'sound',name,'wav')),'wb')as f:
            f.setparams((1,2,fs,len(pcm),'NONE','not compressed'));f.writeframes(pcm.tobytes())
    def axis(z):return np.arange(int(z*fs))/fs
    def env(t,atk,dec):return (1-np.exp(-t/atk))*np.exp(-t/dec)
    def osc(t,f):return np.sin(2*pi*t*f)
    def noise(t,w):
        z=rng.standard_normal(len(t))
        return np.convolve(z,np.hanning(w),mode='same')/math.sqrt(w)
    def bell(t,h):return sum(amp*osc(t,h*mul)*env(t,.002,dec) for amp,mul,dec in [(1,1,.21),(.39,2.008,.12),(.18,3.98,.084)])
    t=axis(1.48)
    write('blast',np.tanh(1.8*(noise(t,42)*env(t,.001,.20)+.31*noise(t,7)*env(t,.001,.065)+.94*osc(t,32+112*np.exp(-14*t))*env(t,.003,.29)+noise(t,185)*env(t,.08,.23))))
    t=axis(1.25);write('gem',bell(t,1046.5)+.72*bell(np.maximum(t-.068,0),1567.98))
    t=axis(.24);write('step',(osc(t,96+140*np.exp(-40*t))+.55*noise(t,19))*env(t,.001,.031))
    write('dig',noise(t,13)*env(t,.002,.058)*(.6+.4*osc(t,39))+noise(t,66)*env(t,.008,.043))
    t=axis(.51);write('throw',(noise(t,41)*.7+osc(t,210+t*725)*.5)*env(t,.05,.07)+.13*bell(t,710))
    write('click',bell(t,587)*np.exp(-17*t))
    write('rock',(osc(t,72)+.4*noise(t,57))*env(t,.001,.077))
    t=axis(2.4);win=np.zeros_like(t)
    for i,h in enumerate([392,493.88,659.26,587.33,783.99,987.77,1174.66]):
        b=np.maximum(t-[0,.10,.20,.33,.51,.51,.51][i],0)
        win+=bell(b,h)+.6*osc(b,h*.5)*env(b,.015,.33)
    write('win',win)
    loop=axis(16);a=np.zeros_like(loop)
    def note(m,start,loud,length,voice):
        t=axis(length);hz=440*2**((m-69)/12)
        y=(bell(t,hz) if voice==0 else (osc(t,hz)+.19*osc(t,hz*2+.18))*env(t,.035,length*.26))
        y*=np.minimum(1,(length-t)*8)
        np.add.at(a,(int(start*fs)+np.arange(len(t)))%len(a),y*loud)
    for i,(base,steps) in enumerate([(38,[62,69,72,76]),(34,[65,69,74,72]),(41,[60,69,76,79]),(36,[64,67,74,72]),(43,[62,70,77,74]),(39,[62,67,70,77]),(34,[60,65,69,74]),(33,[61,67,71,76])]):
        note(base,i*2,.52,2.55,1);note(base+12,i*2+1.25,.25,1.3,1)
        for k,step in enumerate(steps):
            note(step,2*i+[0,.375,.875,1.625][k],.19 if k else .27,1.36,0)
            note(step-12,2*i+.06*k,.13,3.22,1)
    a=a+.19*np.roll(a,16537)+.08*np.roll(a,33075)
    write('cave',a,True)

    # Short UI gestures and material-specific cues. The seed belongs to this generator.
    t=axis(.42)
    for name,pitch,shift,dec in [('focus',760,90,.024),('back',440,-140,.06),('error',196,-54,.091),('open',523,190,.092),('close',659,-188,.083),('switch',310,430,.039),('tick',1176,0,.026),('warning',245,-24,.10)]:
        a=(osc(t,pitch+shift*t*2)+.18*osc(t,2*pitch))*env(t,.003,dec)
        write(name,a+.14*noise(t,11)*env(t,.001,.018))
    t=axis(.92)
    for name,f in [('pickup',783.99),('power',523.25),('time',1046.5),('coin',1174.66),('exit',659.25)]:
        b=np.maximum(0,t-.109)
        write(name,(bell(t,f)+bell(b,1.5*f)*.68)*np.minimum(1,(.92-t)*26))
    for name,f in [('drop',490),('drink',308),('spore',188)]:
        a=np.zeros_like(t)
        for k in range({'drop':1,'drink':6,'spore':3}[name]):
            b=np.maximum(0,t-.093*k);pitch=f*(1+.31*sin(k*7.1))
            a+=osc(b,pitch*(1+.41*(1-np.exp(-19*b))))*env(b,.006,.046)
        write(name,a+noise(t,22)*env(t,.012,.081)*.08)
    for name,f,dec in [('impact',83,.095),('push',61,.126),('bite',191,.064),('hurt',345,.116),('defeat',235,.182),('fizz',750,.148),('insect',247,.068),('wings',122,.168),('door',109,.18),('portal',392,.202),('torch',205,.132)]:
        end=np.minimum(1,(.92-t)*25)
        freq=f*(.75+.56*np.exp(-16*t)+.06*osc(t,18))
        tone=np.sin(2*pi*np.cumsum(freq)/fs)
        blend=.86 if name in ('push','fizz','torch','door') else .24
        a=tone*(1-blend)+blend*noise(t,9 if name in ('fizz','bite','torch') else 54)
        write(name,np.tanh(1.6*a*(.75+.25*osc(t,f/9)))*env(t,.004,dec)*end)
    t=axis(1.65)
    a=np.zeros_like(t)
    for i,f in enumerate((392,329.63,246.94,196)):
        b=np.maximum(t-.165*i,0);a+=(osc(b,f)+.29*osc(b,f*1.5))*env(b,.02,.22)
    write('lost',a*np.minimum(1,(1.65-t)*18))


def maps():
    # The corridors, pockets and supports are authored individually.
    boards=[
    ['###############',
     '#.....R.......#',
     '#.###..###..$.#',
     '#.@ $... ..g..#',
     '#..... ... ...#',
     '#..##. .##....#',
     '#.C.$.....R...#',
     '#......$......#',
     '###############'],
    ['###############',
     '#..R...R.....$#',
     '#.....$....R..#',
     '#..##..###....#',
     '#.@. .R... .b.#',
     '#. .##..$#....#',
     '#.G...S..#....#',
     '#...$..R......#',
     '#.R....#....$.#',
     '###############'],
    ['###############',
     '#..R..$...R..$#',
     '#..#..##...$..#',
     '#..#..G... .g.#',
     '#.C..R...#....#',
     '#..@ $....R...#',
     '#....##..#....#',
     '#..S..R.. ..b.#',
     '#.$.T...$#....#',
     '#...##...R..$.#',
     '###############']]
    ids={'@':0,'g':10,'b':11,'R':6,'$':31,'C':12,'G':9,'S':23,'T':25}
    for i,board in enumerate(boards,1):
        w,h=len(board[0]),len(board)
        assert all(len(q)==w for q in board)
        grid=bytearray();seeds=[];last=0
        for pos,ch in enumerate(''.join(board)):
            tile={'#':0,'.':5}.get(ch,255)
            grid+=bytes([255,255,tile,255,0])
            if ch in ids:
                seeds.append(struct.pack('<BBHH',ids[ch],0,pos-last,65535));last=pos
        while len(grid)%4:grid.append(0)
        name='modern%02d'%i
        header=struct.pack('<4sIIIBBH',b'LVL2',3,20,20+len(grid),w,h,len(seeds))
        export('campaign',name,'lvl2').write_bytes(header+grid+b''.join(seeds))
def main():
    global root,mapping,tile_px
    ap=argparse.ArgumentParser()
    ap.add_argument('--out',type=Path,default=Path(__file__).resolve().parents[1]/'assets/modern')
    ap.add_argument('--tile-size',type=int,choices=(64,128),default=64)
    opts=ap.parse_args()
    root,tile_px=opts.out,opts.tile_size
    mapping={}
    for folder in ('sprites','audio','campaigns'):(root/folder).mkdir(exist_ok=True,parents=True)
    for k,n in enumerate(('hero','moss','azure')):sheet(n,8,8,lambda i,j:bug(i,j,k))
    for k,n in enumerate(('earth','metal','wall')):sheet(n,8 if k==0 else 4,1,lambda i,j:tile(i,j,k))
    for n in ('rock','gem','coin','cola','spray','grenade','bomb','bio','gate','shield','blast','exit','food','flare','gravity'):
        sheet(n,8,1,lambda i,j:prop(i,j,n))
    branding();grotto();soundbank();maps()
    doc={'version':1,'tileSize':tile_px,'campaigns':['modern01','modern02','modern03'],'assets':mapping}
    (root/'manifest.json').write_text(json.dumps(doc,indent=2,sort_keys=True)+'\n',encoding='utf-8',newline='\n')
    entries=[]
    for name in sorted(list(mapping.values())+['manifest.json']):
        entries.append(hashlib.sha256((root/name).read_bytes()).hexdigest()+'  '+name)
    (root/'inventory.sha256').write_text('\n'.join(entries)+'\n',encoding='ascii',newline='\n')
    print(len(mapping),'assets')
if __name__=='__main__':main()
