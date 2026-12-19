"""Validate authored content and shipped assets without requiring the Unity editor."""
from pathlib import Path
import json,re,wave,struct,sys
ROOT=Path(__file__).resolve().parents[1]
RES=ROOT/'Assets/_Project/Resources'
errors=[]
checks=0
def check(condition,message):
 global checks
 checks+=1
 if not condition:errors.append(message)
def load(path):return json.loads(path.read_text(encoding='utf-8-sig'))
catalog=load(RES/'VoiceCatalog.json')['entries']
ids=[entry['id'] for entry in catalog]
check(len(ids)==len(set(ids)),'Duplicate voice IDs')
check(all(entry['text'].strip() for entry in catalog),'Empty speech text')
for entry in catalog:check((RES/'Voice'/f"{entry['id']}.wav").is_file(),f"Missing recorded speech: {entry['id']}")
for n in range(101):
 check('n'+str(n) in ids,'Missing number '+str(n))
 check('volume_'+str(n) in ids,'Missing percentage '+str(n))
for action in ['up','down','left','right','confirm','cancel','pause','interact','listen','repeat','help']:
 check('control_'+action in ids,'Missing control speech: '+action)
for sound in ['focus','confirm','step','blocked','reward','near','correct','retry','left','right','up','down','bird','frog','owl','forest_music']+['note_'+str(n) for n in range(8)]:
 check((RES/'Sounds'/f'{sound}.wav').is_file(),'Missing sound '+sound)
seconds=0
for path in RES.rglob('*.wav'):
 with wave.open(str(path),'rb') as stream:
  check(stream.getnchannels()==1 and stream.getsampwidth()==2 and stream.getframerate()==24000,'Invalid audio format '+path.name)
  check(stream.getnframes()>100,'Empty audio '+path.name)
  seconds+=stream.getnframes()/stream.getframerate()
  frames=stream.readframes(stream.getnframes())
  samples=struct.unpack('<'+'h'*(len(frames)//2),frames)
  check(max(abs(n) for n in samples)<32767,'Clipped audio '+path.name)
  check(any(n!=0 for n in samples),'Silent asset '+path.name)
asset=(RES/'GameContent.asset').read_text(encoding='utf-8')
content=load(RES/'Content.json')
check(len(content['forestLevels'])==5,'Expected five forest levels')
# Compare the serialized ScriptableObject against the exact maps used by the standalone tests.
for level in content['forestLevels']:
 match=re.search(r'^  - id: '+re.escape(level['id'])+r'\n(.*?)(?=^  - id:|^  (?:animalAnswers|regions):)',asset,re.M|re.S)
 check(match is not None,'Missing serialized level '+level['id'])
 if match:
  block=match.group(1)
  for name in ['width','height']:check(f"    {name}: {level[name]}\n" in block,'Serialized dimension mismatch '+level['id'])
  for name in ['start','treasure']:
   compact=f"    {name}: {{x: {level[name]['x']}, y: {level[name]['y']}}}"
   expanded=f"    {name}:\n      x: {level[name]['x']}\n      y: {level[name]['y']}"
   check(compact in block or expanded in block,'Serialized coordinate mismatch '+level['id'])
  obstacles=re.findall(r'^    - \{x: (-?\d+), y: (-?\d+)\}',block,re.M)+re.findall(r'^    - x: (-?\d+)\n      y: (-?\d+)',block,re.M)
  check([(int(x),int(y)) for x,y in obstacles]==[(p['x'],p['y']) for p in level['obstacles']],'Serialized obstacle mismatch '+level['id'])
for sequence in content['melodies']:
 check('  - notes: '+''.join(n.to_bytes(4,'little').hex() for n in sequence['notes']) in asset,'Melody differs between JSON and ScriptableObject')
# Region data and all spoken references are release assets, not design-only fixtures.
regions=content.get('regions',[])
check([r['id'] for r in regions]==['ocean','castle','friendship'],'Expected the three playable regions')
region_ids=[]
for region in regions:
 check(len(region['levels'])==5,'Region must have five levels: '+region['id'])
 for key in ['title','intro','leaf','medal']:check(region[key] in ids,'Unknown regional speech '+region[key])
 for index,level in enumerate(region['levels'],1):
  region_ids.append(level['id'])
  check(level['id']==region['id']+'-'+str(index),'Regional reward order mismatch')
  for key in ['title','goal']:check(level[key] in ids,'Unknown level speech '+level[key])
  if level['material']:check(level['material'] in ids,'Missing story recording '+level['material'])
  for field in ['options','clues','cards','sounds']:
   for key in level[field]:
    check(key in ids,'Missing option recording '+key)
    if key.startswith('sound_'):check((RES/'Sounds'/(key[6:]+'.wav')).is_file(),'Missing demonstration sound '+key)
  for question in level['questions']:
   check(0<=question['answer']<len(question['options']),'Invalid story answer')
   for key in [question['prompt'],question['feedback']]+question['options']:check(key in ids,'Missing question audio '+key)
  for seq in level['sequences']:
   check(bool(seq['values']) and all(0<=n<(8 if level['task']==10 else len(level['options'])) for n in seq['values']),'Invalid regional sequence')
  if level['task']==2:
   from collections import Counter
   check(all(n==2 for n in Counter(level['cards']).values()),'Unpaired memory cards')
check(len(region_ids)==len(set(region_ids))==15,'Expected 15 distinct regional rewards')
workshop=content.get('storyWorkshop',{})
check(workshop.get('openingKey') in ids and workshop.get('endingKey') in ids,'Missing story workshop opening/ending speech')
for group,needs_narration,needs_cue in [('scenes',True,False),('companions',False,True),('sounds',False,True)]:
 choices=workshop.get(group,[])
 check(len(choices)==3,'Expected three story workshop '+group)
 check(len({choice.get('id') for choice in choices})==len(choices),'Duplicate story workshop '+group)
 for choice in choices:
  check(bool(choice.get('label')) and choice.get('speechKey') in ids,'Missing story workshop choice speech '+str(choice.get('id')))
  if needs_narration:check(choice.get('narrationKey') in ids,'Missing story workshop narration '+str(choice.get('id')))
  elif choice.get('narrationKey'):check(False,'Unexpected story workshop narration '+str(choice.get('id')))
  if needs_cue:check((RES/'Sounds'/(choice.get('cue','')+'.wav')).is_file(),'Missing story workshop sound '+str(choice.get('id')))
  elif choice.get('cue'):check(False,'Unexpected story workshop cue '+str(choice.get('id')))
for path in (ROOT/'Assets/_Project/Scripts/Runtime').rglob('*.cs'):
 for key in re.findall(r'"((?:reg_|ocean_|castle_|friendship_|sound_)[a-z0-9_]+)"',path.read_text(encoding='utf-8-sig')):
  if key.endswith('_'):continue
  check(key in ids,'Unknown authored regional speech '+key+' in '+path.name)
# Advanced tasks, finite Chinese lexicon and independent input map.
lessons=content.get('lessons',[]);lexicon=content.get('lexicon',[])
check(len(lessons)==15,'Expected 15 advanced lessons')
check(len(lexicon)==60,'Expected 60 finite dictionary entries')
check(len({w['id'] for w in lexicon})==len(lexicon),'Duplicate dictionary IDs')
check(len({(w['code'],w['text']) for w in lexicon})==len(lexicon),'Duplicate dictionary candidates')
for word in lexicon:
 check(bool(re.fullmatch('[a-z]+',word['code'])),'Invalid candidate spelling '+word['id'])
 check(word['speech'] in ids and word['pronunciation'] in ids,'Missing dictionary speech '+word['id'])
question_ids=[]
for lesson in lessons:
 check(len(lesson['rounds'])==3,'Expected three rounds '+lesson['id'])
 check(lesson['title'] in ids and lesson['description'] in ids,'Missing lesson speech')
 for round in lesson['rounds']:
  check(len(round['variants'])==6,'Expected three tiers with two question sets')
  for q in round['variants']:
   question_ids.append(q['id'])
   for key in ['prompt','hint','feedback','model']:
    if q[key]:check(q[key] in ids,'Missing advanced speech '+q[key])
   for key in q['examples']:check(key in ids,'Missing teaching example '+key)
   if q['kind']==0:
    value=0
    for step in q['calculation']:
     a=value if step['usePrevious'] else step['left'];b=step['right'];op=step['operation']
     check(op!=3 or b>0 and a%b==0,'Invalid division '+q['id'])
     value=a+b if op==0 else a-b if op==1 else a*b if op==2 else a//b if b else -1
     check(0<=value<=100,'Out-of-range math '+q['id'])
    check(str(value)==q['answer'],'Math answer mismatch '+q['id'])
   if q['kind']==4:
    for c in q['answer']:check(c in '。，' or any(w['text']==c for w in lexicon),'Target cannot be typed: '+c)
check(len(question_ids)==len(set(question_ids))==270,'Expected 270 distinct question variants')
learning_map=next(m for m in load(RES/'WonderSound.inputactions')['maps'] if m['name']=='Learning')
for c in 'abcdefghijklmnopqrstuvwxyz':check(any(b['action']=='Letter'+c.upper() and b['path']=='<Keyboard>/'+c for b in learning_map['bindings']),'Missing learning letter '+c)
for n in range(10):
 for path in ['<Keyboard>/'+str(n),'<Keyboard>/numpad'+str(n)]:check(any(b['action']=='Digit'+str(n) and b['path']==path for b in learning_map['bindings']),'Missing learning digit '+path)
for action,key in [('Help','f1'),('Listen','f2'),('Read','f3'),('Delete','backspace'),('Focus','tab'),('Space','space'),('Submit','enter'),('Cancel','escape')]:
 check(any(b['action']==action and b['path']=='<Keyboard>/'+key for b in learning_map['bindings']),'Missing learning control '+key)
for n in range(101,112):check('n'+str(n) in ids,'Missing advanced reward number')
actions=load(RES/'WonderSound.inputactions')['maps'][0]
names=[a['name'] for a in actions['actions']]
check(len(names)==len(set(names)),'Duplicate action names')
bindings=actions['bindings']
for b in bindings:check(b['action'] in names,'Binding references missing action '+b['action'])
for name in ['Up','Down','Left','Right','Confirm','Cancel','Pause','Interact','Listen','Repeat','Help']:
 check(sum(b['action']==name and b['name']=='Custom' for b in bindings)==1,'Missing or duplicated custom slot '+name)
for name,path in [('Confirm','<Keyboard>/enter'),('Confirm','<Gamepad>/buttonSouth'),('Cancel','<Keyboard>/escape'),('Cancel','<Gamepad>/buttonEast'),('Repeat','<Keyboard>/r'),('Repeat','<Gamepad>/buttonWest'),('Help','<Keyboard>/h'),('Help','<Gamepad>/buttonNorth'),('Listen','<Keyboard>/l'),('Listen','<Gamepad>/leftShoulder'),('Navigate','<Gamepad>/dpad'),('Navigate','<Gamepad>/leftStick')]:
 check(any(b['action']==name and b['path']==path for b in bindings),'Missing default input '+path)
music=next(m for m in load(RES/'WonderSound.inputactions')['maps'] if m['name']=='Music')
for i in range(1,9):
 for path in ['<Keyboard>/'+str(i),'<Keyboard>/numpad'+str(i)]:
  check(any(b['action']=='Note'+str(i) and b['path']==path for b in music['bindings']),'Missing numeric note '+path)
check(not any('Arrow' in b['path'] or '/dpad' in b['path'] for b in music['bindings']),'Arrow/dpad input must not play music notes')
for voice in ['xiaoxiao','xiaoyi','yunxi']:
 for entry in catalog:
  path=RES/'VoicePacks'/voice/(entry['id']+'.mp3')
  check(path.is_file() and path.stat().st_size>100,'Missing neural voice '+voice+'/'+entry['id'])
guids={}
for path in (ROOT/'Assets').rglob('*'):
 if path.suffix=='.meta':continue
 meta=Path(str(path)+'.meta')
 check(meta.is_file(),'Missing metadata '+str(path.relative_to(ROOT)))
 if meta.is_file():
  g=re.search(r'^guid: ([a-f0-9]{32})$',meta.read_text(encoding='utf-8'),re.M)
  check(g is not None,'Invalid metadata GUID '+str(meta))
  if g:
   check(g.group(1) not in guids,'Duplicate GUID '+g.group(1));guids[g.group(1)]=path
content_script=re.search(r'm_Script: \{fileID: 11500000, guid: ([a-f0-9]{32})',asset).group(1)
check(content_script in guids and guids[content_script].name=='GameContent.cs','ScriptableObject script reference is broken')
font=RES/'Fonts/NotoSansSC-Regular.otf'
check(font.is_file() and font.stat().st_size>1000000,'Chinese font missing or truncated')
check((RES/'Fonts/OFL.txt').is_file(),'Font license missing')
for definition in (ROOT/'Assets').rglob('*.asmdef'):load(definition)
print(f'Checked {checks} content/asset constraints; {len(catalog)} Chinese voice clips; {len(list(RES.rglob("*.wav")))} total audio files; {seconds:.1f}s recorded audio.')
if errors:
 for error in errors:print('FAIL',error)
 print(f'RESULT: {len(errors)} errors');sys.exit(1)
print('RESULT: all content and asset checks passed.')
