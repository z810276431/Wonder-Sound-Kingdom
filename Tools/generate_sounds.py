"""Generate original, gentle prototype sound effects. No external asset dependencies."""
from pathlib import Path
import wave, math, struct, random
RATE=24000
OUT=Path(__file__).resolve().parents[1]/'Assets/_Project/Resources/Sounds'
OUT.mkdir(parents=True,exist_ok=True)
def write(name,samples):
 with wave.open(str(OUT/(name+'.wav')),'wb') as f:
  f.setparams((1,2,RATE,0,'NONE','not compressed'))
  f.writeframes(b''.join(struct.pack('<h',round(max(-0.8,min(0.8,x))*32767)) for x in samples))
def tone(freq,duration,volume=0.22):
 n=int(duration*RATE)
 return [(math.sin(2*math.pi*freq*i/RATE)+0.18*math.sin(4*math.pi*freq*i/RATE))*volume*min(1,i/(RATE*.015))*math.exp(-4*i/n)*min(1,(n-i)/(RATE*.05)) for i in range(n)]
def silence(t):return [0.0]*int(RATE*t)
def melody(notes,duration=.24):
 result=[]
 for hz in notes: result+=tone(hz,duration)+silence(.07)
 return result
for name,notes in {'focus':[660],'confirm':[660,880],'step':[280],'blocked':[180,160],'reward':[523.25,659.25,783.99,1046.5],'near':[880,1046.5],'correct':[659.25,880],'retry':[392,330],'left':[440,440],'right':[660,660],'up':[440,660,880],'down':[880,660,440]}.items():write(name,melody(notes,.11 if name in ['focus','step'] else .22))
for i,hz in enumerate([261.63,293.66,329.63,349.23,392.00,440.00,493.88,523.25]):write('note_'+str(i),tone(hz,.65))
# Synthetic bird chirps, frog croaks, and owl hoots: distinct, consistently repeatable teaching cues.
bird=[]
for k in range(4):
 phase=0; chirp=[]
 for i in range(int(.18*RATE)):
  t=i/RATE; phase+=2*math.pi*(1800+1800*math.sin(math.pi*t/.18))/RATE
  chirp.append(.22*math.sin(phase)*math.sin(math.pi*t/.18)**2)
 bird+=chirp+silence(.15)
write('bird',bird)
frog=[]
for k in range(3):
 frog += [0.24*math.sin(2*math.pi*120*i/RATE)*(0.5+0.5*math.sin(2*math.pi*29*i/RATE))*math.sin(math.pi*i/(.4*RATE))**2 for i in range(int(.4*RATE))]+silence(.2)
write('frog',frog)
owl=[]
for duration in [.45,.7]:
 owl += [0.22*(math.sin(2*math.pi*360*i/RATE)+.12*math.sin(2*math.pi*720*i/RATE))*math.sin(math.pi*i/(duration*RATE))**2 for i in range(int(duration*RATE))]+silence(.22)
write('owl',owl)
# Loop starts and ends in silence; no sudden transients.
write('forest_music',melody([261.63,329.63,392,329.63,293.66,392,329.63,261.63],1.4)+silence(2))
# Distinct, gentle regional teaching sounds. Names are also spoken during play.
write('conch',melody([220,330,440],.4))
write('bubble',melody([600,900,1200,800],.09))
write('bell',tone(1046.5,1.2,.20))
write('drum',tone(110,.4,.25)+silence(.12)+tone(140,.3,.22))
write('footsteps',melody([190,165,190,165],.16))
rng=random.Random(37)
write('rain',[rng.uniform(-.1,.1)*min(1,i/500)*min(1,(24000-i)/500) for i in range(24000)])
write('shaker',[rng.uniform(-.12,.12)*math.sin(math.pi*i/6000)**2 for i in range(18000)])
write('turtle',melody([330,392,330],.3))
write('shell_pickup',melody([660,880],.16))
write('board',tone(180,.35,.22))
write('celebration',melody([523.25,659.25,783.99,1046.5,783.99,1046.5],.26))
write('clock',melody([392,523.25,659.25],.5))
print('Generated',len(list(OUT.glob('*.wav'))),'original sound assets.')
