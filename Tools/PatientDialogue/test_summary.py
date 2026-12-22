import importlib.util
import unittest
from pathlib import Path
from unittest.mock import patch

spec = importlib.util.spec_from_file_location('bridge', (Path(__file__).parents[1] / 'jan_training_bridge.py'))
bridge = importlib.util.module_from_spec(spec)
spec.loader.exec_module(bridge)


class SummaryTests(unittest.TestCase):
    def answer(self, candidate, route='/case-summary', context=None):
        context = {'answerWasCorrect': False} if context is None else context
        with patch.object(bridge, 'ask_jan', return_value=candidate):
            return bridge.bounded_feedback(route, context)

    def test_drug_names_rejected(self):
        result = self.answer('Use Amoxicillin instead of Ciprofloxacin.')
        self.assertEqual(result, bridge.feedback_options('/case-summary', {'answerWasCorrect':False})[0])

    def test_unknown_drug_name_rejected(self):
        self.assertNotIn('InventedDrug', self.answer('The correct answer is InventedDrug.'))

    def test_valid_alternative_accepted(self):
        option = bridge.feedback_options('/case-summary', {'answerWasCorrect':False})[1]
        self.assertEqual(self.answer(option), option)

    def test_wrong_outcome_rejected(self):
        correct = bridge.feedback_options('/case-summary', {'answerWasCorrect':True})[0]
        self.assertNotEqual(self.answer(correct), correct)

    def test_added_claim_rejected(self):
        option = bridge.feedback_options('/case-summary', {'answerWasCorrect':False})[1]
        self.assertNotEqual(self.answer(option + ' You ignored the symptoms.'), option + ' You ignored the symptoms.')

    def test_score_rejected(self):
        self.assertNotIn('100', self.answer('Your score is 100.'))

    def test_unknown_case_neutral(self):
        result = self.answer('Correct!', context={'answerWasCorrect':None})
        self.assertNotIn('matched', result)
        self.assertNotIn('mismatch', result)

    def test_success_case_has_no_extra_claims(self):
        result = self.answer('You understood all symptoms.', context={'answerWasCorrect':True})
        self.assertIn('selection matched', result)
        self.assertNotIn('symptoms', result)

    def test_session_wrong_selections(self):
        result = self.answer('Amoxicillin', '/session-feedback', {'wrongSelections':[{'caseId':'CASE_01'}]})
        self.assertIn('mismatches', result)

    def test_session_no_errors_does_not_claim_all_correct(self):
        result = self.answer('All skills were perfect.', '/session-feedback', {'wrongSelections':[]})
        self.assertIn('recorded', result)
        self.assertNotIn('perfect', result)

    def test_unavailable_model_uses_fallback(self):
        with patch.object(bridge, 'ask_jan', side_effect=ConnectionRefusedError):
            self.assertEqual(bridge.bounded_feedback('/case-summary', {'answerWasCorrect':False}),
                             bridge.feedback_options('/case-summary', {'answerWasCorrect':False})[0])

    def test_whitespace_normalization(self):
        option = bridge.feedback_options('/case-summary', {'answerWasCorrect':False})[1]
        self.assertEqual(self.answer('\n' + option.replace(' ', '  ') + '\n'), option)


if __name__ == '__main__':
    unittest.main()
