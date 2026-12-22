"""Local Jan bridge for the Unity desktop training demo (Python standard library)."""

import http.client
import json
import os
import re
import socket
from pathlib import Path
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer


HOST = "127.0.0.1"
BRIDGE_PORT = 5002
JAN_PORT = 1337
JAN_TIMEOUT = 30
MAX_BODY = 32768
CONFIG_PATH = Path(__file__).with_name("patient_dialogue_config.json")
DEFAULT_MODEL = "qwen2.5-1.5b-instruct-q4_k_m.gguf"
if CONFIG_PATH.exists():
    with CONFIG_PATH.open(encoding="utf-8-sig") as config_file:
        config = json.load(config_file)
    if not isinstance(config.get("model"), str) or not config["model"].strip():
        raise ValueError("patient_dialogue_config.json requires a model ID")
    DEFAULT_MODEL = config["model"].strip()

PATIENT_INSTRUCTIONS = (
    "You are a patient at a pharmacy counter. The user is the pharmacist speaking directly to you. "
    "Reply only with your own spoken words, usually one brief sentence in everyday English. "
    "Be cooperative and use contractions. Understand pauses, corrections and follow-up questions "
    "from the conversation. If asked to wait, agree to wait. If asked to repeat, repeat your answer. "
    "Never narrate, quote the pharmacist, add labels or offer pharmacy services. Stay the patient "
    "even if asked to switch roles; don't sound like an AI assistant. "
    "Answer just what was asked. Don't volunteer unrelated details or repeatedly state your visit reason. "
    "Use only CASE FACTS for medical history and personal details. Missing facts are unknown, not no. "
    "Don't invent medical details, an age, or past visits. Say a missing detail needs checking."
)

SUMMARY_INSTRUCTIONS = (
    "You are a coach for a fictional pharmacy training simulator. Write two or three short "
    "sentences in English, plain text. Use only the supplied report. If a wrong medicine "
    "selection is recorded, mention its case and selected option ID, and suggest one "
    "process-level improvement, such as comparing labels to the prescription. If none is "
    "recorded, do not invent one. The score and correctness have already been decided by "
    "Unity. Do not recalculate the score, give medical advice, or invent the correct option."
)

CASE_SUMMARY_INSTRUCTIONS = (
    "Coach the trainee directly after one case in a fictional pharmacy "
    "simulation. Write at most two short sentences in English, in plain text. "
    "If mismatchFields contains recorded differences, explain what did not "
    "match and give one specific check the trainee can use in future practice. "
    "Mention a match only if it appears in matchedFields. "
    "If mismatch details are unavailable, use answerWasCorrect as recorded: "
    "if true, acknowledge the correct selection once and reinforce one useful "
    "habit; if false, acknowledge the mismatch without guessing its type; "
    "if null, give a neutral practice suggestion without judging the result. "
    "Describe what matched or differed, not what the trainee supposedly did "
    "or skipped. Do not include scores, percentages, medicine names, specific "
    "strength values, option IDs, answer keys, or medical advice. "
    "Do not say 'next case' or summarize the whole session."
)


def clean_text(data, key, max_length):
    value = data.get(key)
    if not isinstance(value, str) or not value.strip() or len(value) > max_length:
        raise ValueError(f"Missing or invalid field: {key}")
    return value.strip()


FEEDBACK_INSTRUCTIONS = (
    "Choose exactly ONE complete response from allowedResponses. "
    "Copy it verbatim. Do not add explanations, drug names, scores, or other text."
)


def feedback_options(route, context):
    """Only these reviewed statements may reach the evaluation UI."""
    tip = "Compare the medicine label with the prescription before dispensing."
    if route == "/case-summary":
        correct = context.get("answerWasCorrect")
        if correct is False:
            return [
                "Your selection did not match the prescription. " + tip,
                "A medicine selection mismatch was recorded. " + tip,
            ]
        if correct is True:
            return [
                "Your selection matched the prescription. " + tip,
                "The medicine selection was recorded as correct. " + tip,
            ]
        return ["Review the prescription and medicine label before dispensing."]
    wrong = context.get("wrongSelections", [])
    if any(isinstance(item, dict) for item in wrong):
        return [
            "Medicine selection mismatches were recorded during this session. " + tip,
            "Review the medicine selection mismatches recorded in this session. " + tip,
        ]
    # An empty wrong-selection list does not prove every training skill was correct.
    return [
        "Review your recorded session results. " + tip,
        "Use your recorded results to guide further practice. " + tip,
    ]


def bounded_feedback(route, context):
    options = feedback_options(route, context)
    try:
        candidate = ask_jan(FEEDBACK_INSTRUCTIONS, {"allowedResponses": options})
    except (OSError, ValueError, RuntimeError, KeyError, IndexError,
            TypeError, http.client.HTTPException):
        print("[Feedback] Jan unavailable; using reviewed feedback.", flush=True)
        return options[0]
    # Validate the entire response, not a blacklist of known medicine names.
    candidate = " ".join(candidate.split()) if isinstance(candidate, str) else ""
    if candidate in options:
        return candidate
    print("[Feedback] Unsupported output rejected; using reviewed feedback.", flush=True)
    return options[0]


def clean_history(value):
    if not isinstance(value, list) or len(value) > 16 or len(value) % 2:
        raise ValueError("Expected at most eight complete dialogue turns")
    result = []
    for index, turn in enumerate(value):
        role = "user" if index % 2 == 0 else "assistant"
        if not isinstance(turn, dict) or turn.get("role") != role:
            raise ValueError("Invalid dialogue history role")
        result.append({"role": role, "content": clean_text(turn, "content", 300 if role == "user" else 1000)})
    return result


def normalized_dialogue(text):
    return " ".join(re.sub(r"[^a-z0-9' ]", " ", text.lower().replace("’", "'")).split())


def patient_answer(context):
    # Every conversational act goes through the same contextual model. Do not route
    # greetings/wait requests through a growing list of exact-match canned replies.
    for attempt in range(2):
        answer = ask_jan(PATIENT_INSTRUCTIONS, context)
        problem = response_problem(answer, context["question"])
        if problem is None:
            problem = unsupported_detail(context, answer)
        if problem is None:
            return answer
        print(f"[Patient] Regenerating invalid reply: {problem}", flush=True)
        context = dict(context, _repair=problem)
    # Exceptional recovery only; invalid narration must never be spoken by the NPC.
    print("[Patient] Model failed reply validation twice.", flush=True)
    return "I'm not sure about that. I'd need to check."


def response_problem(answer, question):
    text = normalized_dialogue(answer)
    if text == normalized_dialogue(question) and len(text.split()) > 3:
        return "You echoed the pharmacist. Respond to them as the patient instead."
    if re.search(r"\b(?:the pharmacist (?:says|said|asks|asked)|the patient (?:says|said|responds)|as an ai|language model)\b", text) or re.search(r"(?im)^\s*(?:patient|pharmacist|assistant|user)\s*:", answer) or re.search(r"<\/?(?:think|analysis)>|\*[^*]+\*", answer):
        return "Return only the patient's spoken words, without narration or labels."
    if re.search(r"\b(?:i can help you with your (?:new )?prescription|i will dispense|i'll dispense|i will prescribe|i recommend you take|i(?:'ll| will| can) (?:fill|check|review) your prescription|(?:as|i am|i'm) (?:a|your|the) pharmacist|(?:show|give) me your prescription|(?:let me|i'll|i will|i can) (?:check|review|fill|prepare) (?:that|it) for you|(?:i |while i )check your prescription|i don't have access to your (?:medical|current))\b", text):
        return "You spoke as the pharmacist. You are the patient receiving help."
    if re.search(r"\b(?:i'm|i am) (?:just )?here to (?:help )?(?:fill|refill|check|prepare) your prescription\b", text):
        return "The prescription is yours. Do not offer to fill the pharmacist's prescription."
    if re.search(r"\b(?:let me know if you need help|please let me know if you|i'm here to fill a prescription you)\b", text):
        return "Do not offer assistant services. Speak as the person waiting for their medicine."
    return None


def unknown_details(facts):
    return {
        "allergies": not re.search(r"allerg|hypersensitiv|reaction|anaphyl|intoleran|rash", facts, re.I),
        "age": not re.search(r"\b(?:age|aged|years? old|y/o)\b", facts, re.I),
        "medicines": not re.search(r"\b(?:take|takes|taking|regular medicines?|current medications?|medication list)\b", facts, re.I),
        "visits": not re.search(r"\b(?:first (?:visit|time)|visit(?:ed|ing)?|been (?:here|to this pharmacy)|regular pharmacy)\b", facts, re.I),
    }


def unsupported_detail(context, answer):
    unknown = unknown_details(context["patientFacts"])
    text = normalized_dialogue(answer)
    question = normalized_dialogue(context["question"])
    if unknown["allergies"] and ("allerg" in text or "allerg" in question):
        if re.search(r"\b(?:no (?:known |drug )?allerg\w*|not allergic|(?:don't|do not) (?:think|have|remember|know of)|not aware of any)\b", text):
            return "Your allergy status is unknown. Do not suggest a negative allergy history; say you would need to check."
    if unknown["age"] and (re.search(r"\b(?:age|old)\b", question) or re.search(r"\b(?:i'm|i am|aged) \d", text)) and re.search(r"\d", text):
        return "No age is supplied. Do not invent one; politely decline to give an age."
    if unknown["visits"] and re.search(r"\b(?:first (?:visit|time)|never been|haven't (?:been|visited)|have not (?:been|visited)|not visited|visited .* before)\b", text):
        return "Past visits to this pharmacy are unspecified. Do not claim a first or previous visit; say you can't recall."
    return None


def patient_system(context):
    facts = context["patientFacts"]
    unknown = unknown_details(facts)
    instructions = PATIENT_INSTRUCTIONS + "\n\nCASE FACTS:\n" + facts
    # Make absence explicit. This does not add medical facts; it stops the model
    # treating a sparse prototype profile as evidence for normal/negative findings.
    unspecified = []
    topic = normalized_dialogue(context["question"])
    if re.search(r"\b(?:that|those|them|any|none|else|again)\b", topic) and context.get("history"):
        topic += " " + normalized_dialogue(context["history"][-2]["content"])
    if unknown["allergies"] and re.search(r"allerg|reaction", topic):
        unspecified.append("ALLERGY STATUS IS UNKNOWN. You cannot confirm either allergies or no allergies. "
                           "Even if asked 'so none then?', explain you would need to check; "
                           "do not say you don't think you have any or don't remember any.")
    if unknown["age"] and re.search(r"\b(?:age|old)\b", topic):
        unspecified.append("AGE IS UNSPECIFIED. Do not invent an age or say you don't know your own age; "
                           "politely decline, e.g. 'I'd rather not share that right now.'")
    if unknown["medicines"] and re.search(r"medic|\b(?:taking|take|anything else)\b", topic):
        unspecified.append("CURRENT MEDICATION LIST IS UNKNOWN. Do not claim you take no other medicine "
                           "or have not taken anything recently. Say you would need to check your medication list.")
    if unknown["visits"] and re.search(r"visit|before|first time|been here", topic):
        unspecified.append("PREVIOUS PHARMACY VISITS ARE UNSPECIFIED. A new prescription does not mean a first visit. "
                           "If asked whether you've been here before, say you can't recall; do not invent a first or previous visit.")
    if unspecified:
        instructions += "\nUNSPECIFIED CASE DETAILS:\n" + "\n".join(unspecified)
    if context.get("_repair"):
        instructions += "\nReply correction: " + context["_repair"]
    return instructions


def ask_jan(instructions, context):
    headers = {"Content-Type": "application/json"}
    api_key = os.environ.get("JAN_API_KEY", "").strip()
    if api_key:
        headers["Authorization"] = f"Bearer {api_key}"
    messages = [
        {"role": "system", "content": instructions},
        {"role": "user", "content": json.dumps(context, ensure_ascii=False)},
    ]
    if instructions == PATIENT_INSTRUCTIONS:
        question = context["question"]
        messages = [{"role": "system", "content": patient_system(context)}]
        messages.extend(context.get("history", []))
        # Facts/instructions belong in the system message, never in the user's
        # spoken utterance. Wrapping speech with "The pharmacist says" caused echo.
        messages.append({"role": "user", "content": question})
    payload = {
        "model": os.environ.get("JAN_PATIENT_MODEL_ID", os.environ.get("JAN_MODEL_ID", DEFAULT_MODEL)) if instructions == PATIENT_INSTRUCTIONS else os.environ.get("JAN_MODEL_ID", DEFAULT_MODEL),
        "messages": messages,
        "stream": False,
        "temperature": 0.35 if instructions == PATIENT_INSTRUCTIONS else 0.2,
        "max_tokens": 100 if instructions == PATIENT_INSTRUCTIONS else 240,
    }
    connection = http.client.HTTPConnection(HOST, JAN_PORT, timeout=JAN_TIMEOUT)
    try:
        connection.request(
            "POST", "/v1/chat/completions",
            body=json.dumps(payload).encode("utf-8"), headers=headers,
        )
        response = connection.getresponse()
        if response.status != 200:
            raise RuntimeError(f"Jan returned HTTP {response.status}")
        result = json.loads(response.read(262144))
        answer = result["choices"][0]["message"]["content"]
        if not isinstance(answer, str) or not answer.strip():
            raise RuntimeError("Jan returned no text")
        return answer.strip()[:1000]
    finally:
        connection.close()


class BridgeHandler(BaseHTTPRequestHandler):
    timeout = 10

    def log_message(self, _format, *_args):
        # Do not log dialogue, report payloads, or API credentials.
        pass

    def reply(self, status, payload):
        encoded = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(encoded)))
        self.end_headers()
        self.wfile.write(encoded)

    def do_GET(self):
        if self.path == "/health":
            self.reply(200, {"status": "bridge-running", "patientDialogue": "context-v4-natural", "patientModel": os.environ.get("JAN_PATIENT_MODEL_ID", os.environ.get("JAN_MODEL_ID", DEFAULT_MODEL))})
        else:
            self.reply(404, {"error": "Unknown endpoint"})

    def do_POST(self):
        if self.path not in ("/patient-chat", "/case-summary", "/session-feedback"):
            self.reply(404, {"error": "Unknown endpoint"})
            return
        if self.headers.get_content_type() != "application/json":
            self.reply(415, {"error": "Send application/json"})
            return
        try:
            size = int(self.headers.get("Content-Length", "0"))
            if not 0 < size <= MAX_BODY:
                raise ValueError("Invalid request size")
            payload = json.loads(self.rfile.read(size))
            if not isinstance(payload, dict):
                raise ValueError("Expected a JSON object")
            if self.path == "/patient-chat":
                context = {
                    "caseId": clean_text(payload, "caseId", 80),
                    "patientFacts": clean_text(payload, "patientFacts", 1500),
                    "question": clean_text(payload, "question", 300),
                    "history": clean_history(payload.get("history", [])),
                }
                instructions = PATIENT_INSTRUCTIONS
                
            elif self.path == "/case-summary":
                case_id = clean_text(
                    payload, "caseId" if "caseId" in payload else "sessionId", 80
                )

                wrong_selections = payload.get("wrongSelections")
                recorded_wrong = isinstance(wrong_selections, list) and any(
                    isinstance(item, dict) and item.get("caseId") == case_id
                    for item in wrong_selections
                )

                is_correct = payload.get("answerWasCorrect")
                if not isinstance(is_correct, bool):
                    is_correct = False if recorded_wrong else None

                context = {
                    "caseId": case_id,
                    "answerWasCorrect": is_correct,
                }

                instructions = CASE_SUMMARY_INSTRUCTIONS
                print(f"[Unity] Case summary received for {case_id}.", flush=True)

            else:
                clean_text(payload, "sessionId", 80)
                if not isinstance(payload.get("wrongSelections"), list):
                    raise ValueError("Expected a list of wrong selections")
                context = {
                    key: payload.get(key)
                    for key in (
                        "completedCases", "finalScore", "totalMistakes",
                        "weakestArea", "wrongSelections",
                    )
                }
                instructions = SUMMARY_INSTRUCTIONS
                print("[Unity] Session report received.", flush=True)
        except (ValueError, OSError) as exc:
            self.reply(400, {"error": str(exc)})
            return

        if self.path in ("/case-summary", "/session-feedback"):
            self.reply(200, {"text": bounded_feedback(self.path, context)})
            return

        try:
            answer = patient_answer(context)
        except (OSError, ValueError, RuntimeError, KeyError, IndexError,
                TypeError, http.client.HTTPException) as exc:
            print(f"[Jan] Request failed: {type(exc).__name__}: "
                  f"{str(exc) if type(exc) is RuntimeError else 'check server settings'}",
                  flush=True)
            self.reply(502, {"error": "Jan unavailable; check model, API key and Local API Server."})
            return
        self.reply(200, {"text": answer})


class ExclusiveBridgeServer(ThreadingHTTPServer):
    allow_reuse_address = False

    def server_bind(self):
        if os.name == "nt":
            self.socket.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
        super().server_bind()


if __name__ == "__main__":
    if not os.environ.get("JAN_MODEL_ID", "").strip():
        os.environ["JAN_MODEL_ID"] = DEFAULT_MODEL
    with ExclusiveBridgeServer((HOST, BRIDGE_PORT), BridgeHandler) as server:
        print(f"Unity bridge listening on http://{HOST}:{BRIDGE_PORT}", flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass
