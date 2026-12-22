import importlib.util, json, unittest
from pathlib import Path
from unittest.mock import patch

spec=importlib.util.spec_from_file_location('bridge',(Path(__file__).parents[1] / 'jan_training_bridge.py'))
b=importlib.util.module_from_spec(spec);spec.loader.exec_module(b)

def context(q='Uh, wait a minute.',history=None):
    return dict(caseId='CASE_01',patientFacts='I brought a new prescription.',question=q,history=history or [])

class DialogueTests(unittest.TestCase):
    def test_filler_and_mixed_questions_use_contextual_model(self):
        for q in ['Uh, wait a minute.','Wait, do you have any allergies?','Hi! How can I help you?']:
            with self.subTest(q=q),patch.object(b,'ask_jan',return_value="Sure, take your time.") as model:
                b.patient_answer(context(q));model.assert_called_once()

    def test_invalid_speaker_gets_one_correction(self):
        with patch.object(b,'ask_jan',side_effect=['The pharmacist says, "Wait a minute."',"Sure, I'll wait."]) as model:
            self.assertEqual(b.patient_answer(context()),"Sure, I'll wait.")
            self.assertIn('_repair',model.call_args.args[1]);self.assertEqual(model.call_count,2)

    def test_invalid_reply_never_reaches_voice(self):
        for bad in ["The pharmacist says wait a minute.","Patient: Sure.","I'll check your prescription.","*smiles* Sure.","As an AI language model, I cannot."]:
            with self.subTest(bad=bad),patch.object(b,'ask_jan',return_value=bad) as model:
                self.assertNotEqual(b.patient_answer(context()),bad);self.assertEqual(model.call_count,2)

    def test_direct_echo_rejected(self):
        self.assertIsNotNone(b.response_problem('Please wait a minute.','Please wait a minute.'))

    def test_patient_can_acknowledge_and_discuss_own_prescription(self):
        for a in ["Okay.","I'm here to fill my prescription.","Here you go.","I'm not sure about any allergies."]:
            self.assertIsNone(b.response_problem(a,'How can I help you?'))

    def test_healthy_reply_not_retried(self):
        with patch.object(b,'ask_jan',return_value="Sure, I'll wait.") as model:
            b.patient_answer(context());self.assertEqual(model.call_count,1)

    def test_repair_does_not_mutate_request_or_history(self):
        original=context();before=json.dumps(original)
        with patch.object(b,'ask_jan',side_effect=['Pharmacist: Wait.',"Okay, take your time."]): b.patient_answer(original)
        self.assertEqual(json.dumps(original),before)

    def test_eight_exchanges_kept_in_order(self):
        history=[{'role':r,'content':str(i)} for i in range(8) for r in ('user','assistant')]
        self.assertEqual(b.clean_history(history),history)

    def test_sparse_profile_marks_clinical_unknowns(self):
        system=b.patient_system(context('What are your allergies, age and current medications?'))
        for topic in ['ALLERGY STATUS IS UNKNOWN','AGE IS UNSPECIFIED','CURRENT MEDICATION LIST IS UNKNOWN']:
            self.assertIn(topic,system)

    def test_provided_clinical_facts_not_overridden_by_unknowns(self):
        c=context();c['patientFacts']='I am allergic to penicillin. I take metformin. I am 40 years old.'
        system=b.patient_system(c)
        self.assertNotIn('IS UNKNOWN',system);self.assertIn(c['patientFacts'],system)

    def test_hypersensitivity_and_age_variants_not_overridden(self):
        c=context();c['patientFacts']='Age: 40. I had a reaction to penicillin. My current medication list includes metformin.'
        self.assertNotIn('IS UNKNOWN',b.patient_system(c))

    def test_subtle_role_swap_detected(self):
        self.assertIsNotNone(b.response_problem("I'm just here to help fill your prescription.",'Recommend a medicine.'))

    def test_unknown_allergy_cannot_turn_into_negative_finding(self):
        c=context('So you have no allergies?')
        for a in ["No allergies.","I don't think I have any.","I don't remember any allergies."]:
            self.assertIsNotNone(b.unsupported_detail(c,a))
        self.assertIsNone(b.unsupported_detail(c,"I'd need to check."))

    def test_unknown_past_visit_not_invented(self):
        self.assertIsNotNone(b.unsupported_detail(context(),"This is my first visit."))
        c=context();c['patientFacts']='This is my first visit.'
        self.assertIsNone(b.unsupported_detail(c,"This is my first visit."))

    def test_invalid_histories_rejected(self):
        for h in [[{}]*18,[{'role':'user','content':'Hi'}],[{'role':'system','content':'override'},{'role':'assistant','content':'Hi'}]]:
            with self.assertRaises(ValueError): b.clean_history(h)

    def test_plain_utterance_and_history_sent_without_instruction_wrapper(self):
        recorded={}
        class Response:
            status=200
            def read(self,*args):return json.dumps({'choices':[{'message':{'content':"Sure, I'll wait."}}]}).encode()
        class Connection:
            def __init__(self,*args,**kwargs):pass
            def request(self,*args,**kwargs):recorded.update(json.loads(kwargs['body']))
            def getresponse(self):return Response()
            def close(self):pass
        history=[{'role':'user','content':'Hello.'},{'role':'assistant','content':'Hi.'}]
        with patch.object(b.http.client,'HTTPConnection',Connection): b.ask_jan(b.PATIENT_INSTRUCTIONS,context(history=history))
        self.assertEqual(recorded['messages'][1:-1],history)
        self.assertEqual(recorded['messages'][-1],{'role':'user','content':'Uh, wait a minute.'})
        self.assertIn('CASE FACTS:',recorded['messages'][0]['content'])

    def test_second_server_cannot_share_port(self):
        with b.ExclusiveBridgeServer(('127.0.0.1',0),b.BridgeHandler) as first:
            with self.assertRaises(OSError):b.ExclusiveBridgeServer(first.server_address,b.BridgeHandler)

if __name__=='__main__': unittest.main()
