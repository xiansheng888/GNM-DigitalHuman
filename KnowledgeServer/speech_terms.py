"""Local role dictionaries derived from indexed passages. No audio or query history."""
from collections import Counter, defaultdict
from dataclasses import dataclass
from functools import lru_cache
from pathlib import Path
import re

import jieba.posseg as posseg

try:
    from pypinyin import lazy_pinyin
except ImportError:
    lazy_pinyin = None

INDEX_VERSION = 2
IGNORE = set("""问题 区别 不同 关系 方法 主要 原因 进行 常用 情况 相关 处理 具体 注意
    实现 影响 作用 特点 方式 优点 缺点 过程 可能 时候 一般 通过 以下 以上
    产生 表示 需要 提供 包括 介绍 分析 注意事项 以下几点 了解 一样 之间 方面
    例如 说明 比较 进行 存在 是否 选择 决定 其他 什么 为什么 使用 不能 如果 可以
    如何 哪些 解释 叫做 发生 得到 什么样 这个 一个 每个 这样 这种 员工 学生 老师
    什么是 讲解 举例 分别 详细 代表 没有 具有 模拟 流程 企业 示例 有限公司
    表结构 记录 空白行 未填写 预留 公司 科技有限公司""".split())
GENERIC = {'类型', '时间', '工作', '项目', '代码', '函数', '定义', '数据', '原理', '系统'}
HAN = re.compile(r'[\u4e00-\u9fff]+')
LATIN = re.compile(r'(?<![a-zA-Z0-9_.@])[a-zA-Z]{2}[a-zA-Z0-9]{0,8}(?![a-zA-Z0-9_@])')
PRIVATE = re.compile(r'https?://\S+|[\w.+-]+@[\w.-]+|\d{5,}')
NOUN = {'n', 'ng', 'nz', 'vn', 'l', 'i'}


def candidates(line, stop):
    line = PRIVATE.sub(' ', line)
    for word in LATIN.findall(line):
        if any(c.isupper() for c in word):
            yield word
    for span in HAN.findall(line):
        previous = ''
        for word, tag in posseg.cut(span, HMM=False):
            if word in stop or word in IGNORE or tag not in NOUN | {'v', 'a', 'k', 'q'}:
                previous = ''
                continue
            if tag in NOUN and 2 <= len(word) <= 8:
                yield word
            # Keep adjoining components split by the segmenter, including short technical nouns.
            if previous and (tag in NOUN or (len(previous) == 1 and len(word) == 1)) and 2 <= len(previous + word) <= 8:
                yield previous + word
            previous = word if tag in NOUN or tag in ('v', 'a') else ''


def extract_terms(db, base, stop):
    counts, headings = Counter(), Counter()
    rows = db.execute("""SELECT path,section,body FROM passages JOIN files USING(path)
                         WHERE base=? AND status='ready' ORDER BY id""", (base,))
    for path, section, body in rows:
        if Path(path).name.startswith('示例_') or (base == 'school' and (section or '').startswith('企业制度')):
            continue
        title = set(candidates(section or '', stop))
        seen = set()
        for line in body.splitlines():
            terms = set(candidates(line, stop))
            if len(line) <= 80 and line.endswith(('？', '?', '：', ':')):
                title.update(terms)
            seen.update(terms)
        counts.update(seen | title)
        headings.update(title)
    # Count once per passage. Retain rare heading terms even in small collections.
    ranked = sorted(counts, key=lambda w: (-(counts[w] + 2 * headings[w]), -len(w), w))
    return tuple(w for w in ranked if w not in GENERIC | IGNORE and
                 (headings[w] or counts[w] >= 2))[:2000]


@lru_cache(maxsize=8192)
def pronunciation(term):
    # Only cache terms from the local dictionary. Never cache a user's transcript.
    return tuple(lazy_pinyin(term))


def fuzzy(syllables):
    return tuple(re.sub(r'([aei]n)g$', r'\1', re.sub(r'^([zcs])h', r'\1', s)) for s in syllables)


@dataclass(frozen=True)
class Revision:
    start: int
    end: int
    term: str
    strong: bool
    hints: tuple

    def apply(self, text, second):
        revised = text[:self.start] + self.term + text[self.end:]
        # Slight phonetic differences need independent agreement on the entire utterance.
        # Never take unrelated edits (numbers, negation etc.) from the biased pass.
        comparison = re.sub(r'[\s，。？！、,.?!]', '', second)
        prefix = re.sub(r'[\s，。？！、,.?!]', '', text[:self.start])
        suffix = re.sub(r'[\s，。？！、,.?!]', '', text[self.end:])
        if comparison == prefix + self.term + suffix:
            return revised
        if self.strong and comparison.startswith(prefix) and comparison.endswith(suffix):
            # The same syllables may yield different homophones on each pass.
            variant = comparison[len(prefix):len(comparison) - len(suffix)]
            if (len(variant) == len(self.term) and HAN.fullmatch(variant)
                    and not any(c in PROTECTED for c in variant)
                    and tuple(lazy_pinyin(variant)) == pronunciation(self.term)):
                return revised
        return text


def propose(text, words, passages):
    # Only consider terms attested by this query's retrieved passages.
    evidence = {}
    by_sound = defaultdict(list)
    for word in words:
        hits = [p for p in passages if word in p]
        if hits:
            evidence[word] = hits
            if HAN.fullmatch(word):
                by_sound[fuzzy(pronunciation(word))].append(word)
    anchors = [w for w in evidence if w in text]
    options = []
    for run in HAN.finditer(text):
        sounds = lazy_pinyin(run.group())
        keys = fuzzy(sounds)
        for offset in range(len(keys)):
            start = run.start() + offset
            for n in range(2, min(8, len(keys) - offset) + 1):
                terms = by_sound.get(keys[offset:offset+n])
                if not terms:
                    continue
                end = start + n
                source = text[start:end]
                if source in words or any(source in p for p in passages):
                    continue
                for term in terms:
                    diff = [(a, b) for a, b in zip(sounds[offset:offset+n], pronunciation(term)) if a != b]
                    if diff and (n < 3 or len(diff) > 1):
                        continue
                    if any(a != b and (a in PROTECTED or b in PROTECTED) for a, b in zip(source, term)):
                        continue
                    # A separate topic word must occur in both the question and the same passage.
                    nearby = [a for a in anchors if a in text[:start] or a in text[end:]]
                    shared = [a for a in nearby if a not in term and any(a in p for p in evidence[term])]
                    if not shared:
                        continue
                    phrase = paired_phrase(text, start, end, term, shared, evidence[term])
                    # For short words outside a comparison, require two supporting
                    # passages and both terms together in a heading.
                    support = [p for p in evidence[term] if any(a in p for a in shared)]
                    strong = not diff and bool(phrase or len(support) >= 2)
                    if n == 2 and not phrase:
                        titles = [p.partition('\n')[0] for p in support]
                        if len(support) < 2 or not any(term in t and any(a in t for a in shared) for t in titles):
                            continue
                        strong = any(a == b for a, b in zip(source, term))
                    hints = [term, *shared]
                    if phrase and len(phrase) <= 10:
                        hints.insert(0, phrase)
                    elif not phrase:
                        # Supply neighboring syllables as a phrase even when the isolated
                        # term is already in the built-in list.
                        context = text[max(run.start(), start-2):start] + term + text[end:min(run.end(), end+2)]
                        if len(term) < len(context) <= 10:
                            hints.insert(0, context)
                    score = (not diff, bool(phrase), n, len(evidence[term]))
                    options.append((score, Revision(start, end, term, strong, tuple(hints[:10]))))
    if not options:
        return None
    options.sort(key=lambda pair: pair[0], reverse=True)
    if len(options) > 1 and options[0][0] == options[1][0]:
        return None
    return options[0][1]


PROTECTED = set('不没无非否未别禁零一二三四五六七八九十百千万亿两年月日')


def paired_phrase(text, start, end, term, anchors, passages):
    for anchor in sorted(anchors, key=len, reverse=True):
        for join in ('和', '与', '跟', '或', '、', '以及', '对比'):
            if text[:start].endswith(anchor + join):
                left, right = anchor, term
            elif text[end:].startswith(join + anchor):
                left, right = term, anchor
            else:
                continue
            if any(re.search(re.escape(left) + r'\s*(?:[和与跟或、]|以及|对比)\s*' + re.escape(right), p)
                   for p in passages):
                return left + join + right
    return ''


def plan(lib, base, text, words):
    # Skip optional correction when a sync/query owns the index or the snapshot changed.
    if not lazy_pinyin or not words or not 2 <= len(text) <= 180 or not lib.mutex.acquire(False):
        return None
    try:
        if lib.speech_terms.get(base) is not words:
            return None
        from answers import retrieve
        rows = retrieve(lib, base, text)
    finally:
        lib.mutex.release()
    passages = [r['section'] + '\n' + r['body'] for r in rows
                if not (base == 'school' and r['section'].startswith('企业制度'))]
    return propose(text, words, passages) if passages else None
