"""Private CPU recognizer. Only the parent knowledge server owns an HTTP port."""
import json
import sys
import time

from prepare_asr import MODELS, assets, valid
from hotwords import vocabulary, normalize_terms


class Recognizer:
    def __init__(self):
        from funasr_onnx import ContextualParaformer, Fsmn_vad, CT_Transformer

        if not all(valid(path, digest) for path, _, _, digest in assets()):
            raise ValueError('Missing or corrupted model')
        self.vad = Fsmn_vad(str(MODELS/'vad'), quantize=True, intra_op_num_threads=2)
        self.asr = ContextualParaformer(str(MODELS/'asr'), intra_op_num_threads=4)
        self.punc = CT_Transformer(str(MODELS/'punc'), quantize=True, intra_op_num_threads=2)

    def transcribe(self, pcm, words):
        import numpy as np

        samples = np.frombuffer(pcm, dtype='<i2').astype(np.float32) / 32768.0
        if np.max(np.abs(samples)) < 0.001:
            return ''
        spans = self.vad(samples)[0]
        if not spans:
            return ''
        # Pad both ends, preserving natural pauses inside a single question.
        start = max(0, spans[0][0] - 150) * 16
        end = (spans[-1][1] + 150) * 16
        result = self.asr(samples[start:end], hotwords=' '.join(words))
        if not result:
            return ''
        prediction = result[0]['preds']
        text = prediction if isinstance(prediction, str) else prediction[0]
        return self.punc(text)[0].strip() if text.strip() else ''


def main():
    source, output = sys.stdin.buffer, sys.stdout.buffer
    sys.stdout = sys.stderr  # Keep dependency messages out of the response pipe.

    def reply(data):
        output.write(json.dumps(data).encode('ascii') + b'\n')
        output.flush()

    recognizer = Recognizer()
    reply({'ready': True})
    while header := source.readline(4096):
        size, base, hints, retry = json.loads(header)
        if not 0 < size <= 21 * 32000:
            break
        pcm = source.read(size)
        if len(pcm) != size:
            break
        started = time.perf_counter()
        try:
            words = vocabulary(base, recognizer.asr.vocab, hints, retry)
            text = normalize_terms(base, recognizer.transcribe(pcm, words))
            reply(dict(transcript=text, base=base, hotword_count=len(words), duration_ms=size // 32,
                       hint_count=len(set(words).intersection(w.lower() for w in hints)),
                       processing_ms=round((time.perf_counter() - started) * 1000)))
            del text
        except Exception:
            # Never log request content or exception locals.
            reply({'error': 'inference'})
        finally:
            del pcm


if __name__ == '__main__':
    main()
