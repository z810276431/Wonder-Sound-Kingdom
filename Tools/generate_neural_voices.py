"""Generate offline natural narration with edge-tts. Only authored game text is sent.
Install the pinned generator: python -m pip install -r Tools/voice-requirements.txt
The game itself never calls a speech service. All output goes into its Resources.
"""
from pathlib import Path
import argparse,asyncio,hashlib,json,os,urllib.request
import edge_tts
ROOT=Path(__file__).resolve().parents[1]
VOICES={"xiaoxiao":"zh-CN-XiaoxiaoNeural","xiaoyi":"zh-CN-XiaoyiNeural","yunxi":"zh-CN-YunxiNeural"}
async def generate(selected,proxy):
    catalog=json.loads((ROOT/"Assets/_Project/Resources/VoiceCatalog.json").read_text(encoding="utf-8"))["entries"]
    base=ROOT/"Assets/_Project/Resources/VoicePacks"
    cache_path=ROOT/"Tools/voice-generation-cache.json"
    cache=json.loads(cache_path.read_text(encoding="utf-8")) if cache_path.exists() else {}
    gate=asyncio.Semaphore(4)
    finished=0
    errors=[]
    async def one(voice_id,entry):
        nonlocal finished
        folder=base/voice_id;folder.mkdir(parents=True,exist_ok=True)
        path=folder/(entry["id"]+".mp3")
        key=voice_id+"/"+entry["id"]
        fingerprint=hashlib.sha256((VOICES[voice_id]+"|-5%|"+entry["text"]).encode()).hexdigest()
        if path.exists() and path.stat().st_size>100 and cache.get(key)==fingerprint:return
        async with gate:
            for attempt in range(5):
                try:
                    temporary=ROOT/"Temp"/"VoiceGeneration"/voice_id/(entry["id"]+".part")
                    temporary.parent.mkdir(parents=True,exist_ok=True)
                    await edge_tts.Communicate(entry["text"],VOICES[voice_id],rate="-5%",proxy=proxy,connect_timeout=20,receive_timeout=45).save(str(temporary))
                    if temporary.stat().st_size<100:raise RuntimeError("Empty audio")
                    temporary.replace(path);cache[key]=fingerprint;finished+=1
                    cache_path.write_text(json.dumps(cache,indent=2),encoding="utf-8")
                    if finished%30==0:print(f"Generated {finished} updated clips",flush=True)
                    return
                except Exception as error:
                    if attempt==4:errors.append(f"{key}: {type(error).__name__}")
                    else:await asyncio.sleep(min(2**attempt,8))
    await asyncio.gather(*(one(voice_id,entry) for voice_id in selected for entry in catalog))
    if errors:raise RuntimeError("Voice generation incomplete: "+"; ".join(errors))
    print(f"Complete: {len(selected)} voices, {len(catalog)} phrases each, {finished} generated this run.",flush=True)
if __name__=="__main__":
    parser=argparse.ArgumentParser();parser.add_argument("--voice",choices=list(VOICES),action="append")
    parser.add_argument("--proxy",default=urllib.request.getproxies().get("https"))
    args=parser.parse_args();asyncio.run(generate(args.voice or list(VOICES),args.proxy))
