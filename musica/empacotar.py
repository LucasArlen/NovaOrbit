import numpy as np,wave,zlib,sys
w=wave.open(sys.argv[1]); x=np.frombuffer(w.readframes(w.getnframes()),'<i2').reshape(-1,2).astype(float); n=len(x)//2
y=np.stack([np.fft.irfft(np.fft.rfft(x[:,c])[:n//2+1],n)/2 for c in(0,1)],1); y=np.clip(np.round(y),-32768,32767).astype(np.int64)
l,r=y[:,0],y[:,1]; s=l-r; m=r+(s>>1)
def plan(v):
    d=v.copy()
    for _ in range(2): d=np.diff(d,prepend=0)
    d=d.astype('<i4').astype('<i2').view(np.uint8).reshape(-1,2); return d[:,0].tobytes()+d[:,1].tobytes()
raw=plan(m)+plan(s); z=zlib.compress(raw,9); open(sys.argv[2],'wb').write(z)
print(n,'amostras', len(z)//1024,'KB de',len(raw)//1024,'KB; pico',abs(y).max())
y.astype('<i2').tofile(sys.argv[2]+'.pcm')
