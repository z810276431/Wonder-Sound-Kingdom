"""Create a licensed Doubao offline voice pack using the official Volcengine API.
Requires VOLCENGINE_API_KEY. The key never enters Assets, save data or game builds.
No network call is made unless this script is explicitly run with the credential.
Official API: https://www.volcengine.com/docs/6561/1598757
"""
from pathlib import Path
import argparse,base64,hashlib,json,os,urllib.request,uuid
ROOT=Path(__file__).resolve().parents[1]
API="https://openspeech.bytedance.com/api/v3/tts/unidirectional"
def synthesize(text,speaker,resource,key):
    payload={"user":{"uid":"wonder-sound-content-author"},"req_params":{"text":text,"speaker":speaker,"audio_params":{"format":"mp3","sample_rate":24000,"speech_rate":-5}}}
    request=urllib.request.Request(API,data=json.dumps(payload,ensure_ascii=False).encode(),headers={"Content-Type":"application/json","X-Api-Key":key,"X-Api-Resource-Id":resource,"X-Api-Request-Id":str(uuid.uuid4())})
    audio=bytearray();complete=False
    with urllib.request.urlopen(request,timeout=60) as response:
        for raw in response:
            if not raw.strip():continue
            item=json.loads(raw)
            if item.get("code") not in [0,20000000]:raise RuntimeError("Speech service rejected request; code="+str(item.get("code")))
            if item.get("data"):audio.extend(base64.b64decode(item["data"],validate=True))
            if item.get("code")==20000000:complete=True
    if not complete or len(audio)<100:raise RuntimeError("Speech service returned incomplete audio")
    return audio

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--speaker",required=True,help="A speaker ID enabled in your Volcengine account")
    parser.add_argument("--resource",default="seed-tts-2.0")
    args=parser.parse_args();key=os.environ.get("VOLCENGINE_API_KEY")
    if not key:raise SystemExit("Set VOLCENGINE_API_KEY in this terminal first. Do not commit it or put it inside the game.")
    catalog=json.loads((ROOT/"Assets/_Project/Resources/VoiceCatalog.json").read_text(encoding="utf-8"))["entries"]
    out=ROOT/"Assets/_Project/Resources/VoicePacks/doubao";out.mkdir(parents=True,exist_ok=True)
    manifest=out/"provider.json"
    if manifest.exists():manifest.unlink()
    for index,entry in enumerate(catalog):
        # Always regenerate when asked, so an existing pack cannot silently mix different speakers.
        payload=synthesize(entry["text"],args.speaker,args.resource,key)
        target=out/(entry["id"]+".mp3");temporary=target.with_suffix(".part")
        temporary.write_bytes(payload);temporary.replace(target)
        print(f"{index+1}/{len(catalog)} {entry['id']}",flush=True)
    (out/"provider.json").write_text(json.dumps({"provider":"Volcengine Doubao","speaker":args.speaker,"resource":args.resource,"phrases":len(catalog)},ensure_ascii=False,indent=2),encoding="utf-8")
    print("Doubao voice pack complete. Reimport, validate and rebuild the Unity game.")
if __name__=="__main__":main()
