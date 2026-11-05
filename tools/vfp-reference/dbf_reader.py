# Minimal VFP DBF/FPT reader used to export desktop reference tables.
import struct,datetime,json,collections
def read(path,fpt=None):
    b=open(path,'rb').read()
    n,hl,rl=struct.unpack('<IHH',b[4:12])
    fields=[];o=32
    while b[o]!=0x0D:
        name=b[o:o+11].split(b'\0')[0].decode();t=chr(b[o+11]);off=struct.unpack('<I',b[o+12:o+16])[0];ln=b[o+16];dc=b[o+17];fields.append((name,t,off,ln,dc));o+=32
    m=open(fpt,'rb').read() if fpt else None
    bs=struct.unpack('>H',m[6:8])[0] if m else 0
    rows=[]
    for i in range(n):
        r=b[hl+i*rl:hl+(i+1)*rl]
        if r[0:1]==b'*': continue
        d={}
        for name,t,off,ln,dc in fields:
            v=r[off:off+ln]
            if t=='C': d[name]=v.decode('cp1252').rstrip()
            elif t=='L': d[name]=v in (b'T',b't',b'Y',b'y')
            elif t=='N': s=v.decode().strip(); d[name]=float(s) if s else 0.0
            elif t=='D': s=v.decode().strip(); d[name]=f'{s[:4]}-{s[4:6]}-{s[6:]}' if s else None
            elif t=='M':
                blk=struct.unpack('<I',v)[0]
                if blk and m:
                    typ,l=struct.unpack('>II',m[blk*bs:blk*bs+8]); d[name]=m[blk*bs+8:blk*bs+8+l].decode('cp1252','replace')
                else: d[name]=''
        rows.append(d)
    return rows
