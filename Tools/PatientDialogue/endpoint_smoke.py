import io,json,time,urllib.request,wave
from pathlib import Path
base='http://127.0.0.1:'
facts='I am here to fill a new prescription. This is my first visit to this pharmacy. I brought my prescription with me.'
history=[];rows=[]
for q in ['Hello, how can I help you today?','Uh, wait a minute.','Could I see your prescription?','Do you have any allergies?','So no allergies then?','Have you been here before?']:
    started=time.perf_counter()
    request=urllib.request.Request(base+'5002/patient-chat',data=json.dumps(dict(caseId='CASE_01',patientFacts=facts,question=q,history=history)).encode(),headers={'Content-Type':'application/json'})
    with urllib.request.urlopen(request,timeout=40) as response:a=json.load(response)['text']
    row=dict(question=q,answer=a,seconds=round(time.perf_counter()-started,3));print(json.dumps(row),flush=True);rows.append(row)
    history=(history+[dict(role='user',content=q),dict(role='assistant',content=a)])[-16:]
request=urllib.request.Request(base+'5004/synthesize',data=json.dumps({'text':rows[0]['answer']}).encode(),headers={'Content-Type':'application/json'})
started=time.perf_counter()
with urllib.request.urlopen(request,timeout=40) as response:audio=response.read()
with wave.open(io.BytesIO(audio)) as wav:
    voice=dict(rate=wav.getframerate(),channels=wav.getnchannels(),frames=wav.getnframes(),seconds=round(time.perf_counter()-started,3))
    assert wav.getnframes()>0 and wav.getframerate()==24000
print(json.dumps({'voice':voice}),flush=True)
Path(__file__).with_name('endpoint-smoke.json').write_text(json.dumps(dict(dialogue=rows,voice=voice),indent=2),encoding='utf-8')
