import struct, zlib
def parse(path):
    data=open(path,'rb').read()
    ver=struct.unpack('<I',data[23:27])[0]; big=ver>=7500
    def rp(o):
        t=chr(data[o]);o+=1
        if t in 'YCILFD':
            fmt={'Y':'<h','C':'<?','I':'<i','L':'<q','F':'<f','D':'<d'}[t]
            return struct.unpack_from(fmt,data,o)[0],o+struct.calcsize(fmt)
        if t in 'fdlib':
            n,enc,cl=struct.unpack_from('<III',data,o);o+=12
            raw=data[o:o+cl];o+=cl
            b=zlib.decompress(raw) if enc else raw
            f={'f':'f','d':'d','l':'q','i':'i','b':'?'}[t]
            return list(struct.unpack('<%d%s'%(n,f),b)),o
        n=struct.unpack_from('<I',data,o)[0];o+=4
        return data[o:o+n],o+n
    def node(o):
        if big: end,np_,pl=struct.unpack_from('<QQQ',data,o);o+=24
        else: end,np_,pl=struct.unpack_from('<III',data,o);o+=12
        nl=data[o];o+=1
        if end==0: return None,o
        name=data[o:o+nl].decode();o+=nl
        props=[]
        for _ in range(np_):
            v,o=rp(o);props.append(v)
        kids=[]
        while o<end:
            k,o2=node(o)
            if k is None: o=o2;break
            kids.append(k);o=o2
        return (name,props,kids),end
    top=[];o=27
    while o<len(data)-200:
        n,o=node(o)
        if n is None: break
        top.append(n)
    return top
def child(n,name):
    for k in n[2]:
        if k[0]==name: return k
def p70(n):
    d={}
    c=child(n,'Properties70')
    if c:
        for pn,pp,pk in c[2]: d[pp[0].decode()]=pp[4:]
    return d
