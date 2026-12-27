# Eclipse: ambiente em Ré menor, 96 s. Tudo é calculado em círculo, então o fim emenda no começo.
import numpy as np, wave, sys
R=48000; L=96; N=R*L; t=np.arange(N)/R; rng=np.random.default_rng(7)
hz=lambda m:440*2**((m-69)/12)
loop=lambda f:round(f*L)/L                      # frequência que fecha um número inteiro de ciclos
def window(start,length,edge):                 # presença do acorde, em círculo
    x=(t-start+edge/2)%L; up=np.clip(x/edge,0,1); down=np.clip((length+edge-x)/edge,0,1)
    return np.sin(up*np.pi/2)**2*np.sin(down*np.pi/2)**2
mix=np.zeros((2,N)); wet=np.zeros((2,N))
chords=[(38,[50,57,60,64,65]),(34,[50,53,57,58,65]),(31,[50,55,58,62,69]),(33,[52,55,57,60,64])] # Dm9 Bb7M Gm9 Am7
def pad(i):
    rng=np.random.default_rng(100+i); bass,notes=chords[i]; mix=np.zeros((2,N)); wet=np.zeros((2,N))
    e=window(i*24,24,9)
    for m in notes:
        # A mesma onda nos dois lados: só o volume muda um pouco, conforme a posição da nota.
        v=np.zeros(N); p=rng.uniform(.44,.56)
        for cents in(-3,3):
            f=hz(m)*2**(cents/1200)
            for h in range(1,8):
                if f*h>5000: break
                a=h**-1.1/(1+(f*h/1150)**2)
                slow=1+0.25*np.sin(2*np.pi*loop(rng.uniform(.03,.08))*t+rng.uniform(0,6.28))
                v+=a*slow*np.sin(2*np.pi*loop(f*h)*t+rng.uniform(0,6.28))
        v*=e
        for ch,g in((0,2*(1-p)),(1,2*p)): mix[ch]+=v*g*.024; wet[ch]+=v*g*.014
    b=sum(g*np.sin(2*np.pi*loop(hz(bass)*k)*t) for k,g in((1,1),(2,.55),(3,.18)))*e*.040
    mix+=b

    return mix,wet
from concurrent.futures import ThreadPoolExecutor
with ThreadPoolExecutor(4) as pool:
    for m,w in pool.map(pad,range(4)): mix+=m; wet+=w
# piano de feltro: poucas notas, distantes
for at,m,g in[(3,69,.8),(9.5,76,.55),(14,72,.6),(27,65,.75),(33.5,74,.5),(39,69,.6),(51,70,.75),(58,74,.55),(63,62,.6),(75,64,.75),(81.5,72,.5),(88,67,.55)]:
    n=int(R*7); u=np.arange(n)/R; f=hz(m)
    note=sum(k**-1.35*np.exp(-u*(.55+.45*k))*np.sin(2*np.pi*f*k*np.sqrt(1+.0004*k*k)*u) for k in range(1,7))
    note*=np.clip(u/.012,0,1)*np.clip((7-u)/1,0,1)*g
    pan=rng.uniform(.42,.58); idx=(int(at*R)+np.arange(n))%N
    for ch,p in((0,1-pan),(1,pan)): mix[ch][idx]+=note*p*.075; wet[ch][idx]+=note*p*.26
# reverberação longa e ar, em círculo
u=np.arange(R*7)/R
common=rng.standard_normal(len(u))
F=np.fft.rfftfreq(N,1/R)
for ch in(0,1):
    ir=np.zeros(N); ir[:len(u)]=(.8*common+.6*rng.standard_normal(len(u)))*np.exp(-u/1.5)*np.clip(u/.03,0,1); ir/=np.sqrt((ir**2).sum())
    shape=1/(1+(F/4200)**2)*(F/(F+140))
    mix[ch]+=np.fft.irfft(np.fft.rfft(wet[ch])*np.fft.rfft(ir)*shape,N)*.9
    air=np.fft.irfft(np.fft.rfft(rng.standard_normal(N))*np.exp(-((F-900)/700)**2),N)
    mix[ch]+=air/air.std()*.0045*(1+.6*np.sin(2*np.pi*t/24))
    X=np.fft.rfft(mix[ch]); X*=F/(F+18)**1; mix[ch]=np.fft.irfft(X,N)
mix*=10**(-21/20)/np.sqrt((mix**2).mean()); peak=np.abs(mix).max()
if peak>.5: mix=np.tanh(mix/.7)*.7
o=(mix.T*32767+rng.uniform(-.5,.5,(N,2))).astype('<i2')
with wave.open(sys.argv[1],'wb') as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(R); w.writeframes(o.tobytes())
x=o/32767; db=lambda v:20*np.log10(v)
print(f'{L} s, media {db(np.sqrt((x**2).mean())):.1f} dB, pico {db(abs(x).max()):.1f} dB')
print(f'emenda: salto {abs(x[0]-x[-1]).max():.5f}, maior salto normal {abs(np.diff(x,axis=0)).max():.5f}')
print('volume a cada 8 s:',[round(float(db(np.sqrt((x[k*8*R:(k+1)*8*R]**2).mean()))),1) for k in range(12)])
P=np.abs(np.fft.rfft(x.mean(1)))**2; tot=P.sum()
print('energia: ',{n:f'{P[(F>=a)&(F<b)].sum()/tot*100:.1f}%' for n,a,b in(('sub <80',0,80),('grave 80-250',80,250),('medio 250-1k',250,1000),('1k-4k',1000,4000),('>4k',4000,24000))}, 'semelhanca entre os lados',round(float(np.corrcoef(x.T)[0,1]),2))

# batida entre os lados: compara a frequência dos picos mais fortes de cada um
A=[np.abs(np.fft.rfft(x[:,c])) for c in(0,1)]; top=[set(np.argsort(a)[-40:]) for a in A]
print('picos iguais nos dois lados:',len(top[0]&top[1]),'de 40; diferenca de volume entre os lados',round(float(db(x[:,0].std()/x[:,1].std())),2),'dB')
