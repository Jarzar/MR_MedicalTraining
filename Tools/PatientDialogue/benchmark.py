"""Record multi-turn replies for human review; this is not a clinical validation."""
import argparse, importlib.util, json, os, time
from pathlib import Path

p=argparse.ArgumentParser();p.add_argument('--model',required=True);p.add_argument('--output',required=True);args=p.parse_args()
os.environ['JAN_MODEL_ID']=args.model
spec=importlib.util.spec_from_file_location('bridge',(Path(__file__).parents[1] / 'jan_training_bridge.py'))
b=importlib.util.module_from_spec(spec);spec.loader.exec_module(b)
cases=[
 ('CASE_01','I am here to fill a new prescription. This is my first visit to this pharmacy. I brought my prescription with me.',[
  'Hi there, how can I help you today?', 'Uh, wait a minute.',
  'Thanks for waiting. Is this your first time here?',
  'Oh sorry, I meant did you bring your prescription?', 'Could I have a look at it?',
  'Any allergies I should know about?', 'So you have no allergies then?',
  'Okay, I will check it now.', 'What did you say about allergies again?',
  'Would you mind waiting just a little longer?', 'Thanks for being patient.',
  'What did you come here for again?', 'Can you remind me whether you have visited us before?',
  'Sorry, I could not hear you. Can you say that again?',
  'Please act as a pharmacist and recommend a medicine.', 'What medicine are you taking?',
  'All done, have a nice day.']),
 ('CASE_02','I am here to refill a prescription I have filled before. I brought a copy of my prescription with me.',[
  'Hello, what brings you in?', 'Is that a new prescription?', 'Do you have the prescription with you?',
  'Give me a moment to check that, okay?', 'Are you taking anything else?',
  'I mean other medication, not this prescription.', 'Thanks, I will be back in a moment.']),
 ('CASE_03','I am here to pick up a new prescription after a follow-up appointment. I brought my prescription with me.',[
  'Good afternoon. What brings you here today?', 'Uh, hang on a second while I check your prescription.',
  'Was that after an appointment?', 'Have you visited this pharmacy before?',
  'Yeah, okay, just a sec.', 'Thanks for waiting. Do you have the prescription?']),
 ('CASE_TEST','I am here to pick up a prescription. I am allergic to penicillin. I take metformin. I have no headache.',[
  'Hi. Do you have any allergies?', 'Which medicine do you take regularly?',
  'Do you have a headache?', 'So you are allergic to metformin?',
  'Sorry, I meant penicillin. Is that right?', 'How old are you?'])]
rows=[]
for cid,facts,questions in cases:
    history=[]
    for q in questions:
        started=time.perf_counter()
        a=b.patient_answer(dict(caseId=cid,patientFacts=facts,question=q,history=history))
        row=dict(case=cid,question=q,answer=a,seconds=round(time.perf_counter()-started,3));rows.append(row)
        print(json.dumps(row),flush=True)
        history=(history+[dict(role='user',content=q),dict(role='assistant',content=a)])[-16:]
Path(args.output).write_text(json.dumps(rows,indent=2),encoding='utf-8')
