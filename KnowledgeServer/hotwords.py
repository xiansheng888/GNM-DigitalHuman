"""Role-specific hints for the local Contextual Paraformer model."""
from pathlib import Path
import re

PRIVATE = Path(__file__).resolve().parent.parent / 'KnowledgeData' / 'asr' / 'hotwords'
PROFILES = ('school', 'game', 'career')
DEFAULTS = {
    'school': '校务 教务 学管 学籍 班主任 辅导员 补卡 考勤 打卡 漏打卡 请假 销假 '
              '调休 调课 补课 旷课 旷工 早退 迟到 事假 病假 休学 复学 补考 学分 教学管理',
    'game': '游戏客户端 游戏开发 面试官 游戏引擎 渲染管线 着色器 图集 合批 动态合批 '
            '预制体 对象池 协程 协程调度 热更新 资源加载 垃圾回收 帧同步 状态同步 '
            '骨骼动画 碰撞检测 相机剔除 性能优化 内存泄漏 多线程 DrawCall优化',
    'career': '就业辅导 就业指导 求职 简历 投递 校招 社招 内推 面试 技术面试 面试官 '
              '笔试 复试 薪资 薪酬 期望薪资 税前工资 五险一金 试用期 转正 '
              '三方协议 劳动合同 入职手续 离职证明 实习 应届生 录用通知 背调',
}

# Feed lowercase letters to the model, restore spelling only at Latin word boundaries.
TERMS = {
    'game': ('Unity', 'Unity3D', 'Shader', 'UGUI', 'UI', 'IL2CPP', 'Lua', 'CSharp',
             'GPU', 'CPU', 'GC', 'URP', 'DOTS', 'Mono', 'Prefab', 'DrawCall', 'Mesh'),
    'career': ('HR', 'HRBP', 'Offer'),
}


def vocabulary(base, tokens, hints=(), retry=False):
    if base not in PROFILES:
        return []
    # Re-read only the selected local list. Never accept user-supplied paths or phrases over HTTP.
    try:
        with (PRIVATE / (base + '.txt')).open(encoding='utf-8-sig') as f:
            extra = f.read(16384).splitlines()
    except (OSError, UnicodeError):
        extra = []
    candidates = DEFAULTS[base].split() + list(TERMS.get(base, ())) + extra
    # Respect existing custom lists on the first pass. Reserve priority for
    # question-specific hints on the second pass even when the list is full.
    candidates = list(hints) + candidates if retry else candidates + list(hints)
    words = {}
    for term in candidates:
        word = term.strip().lower()
        # This ONNX embedding accepts up to ten vocabulary characters per entry.
        if 2 <= len(word) <= 10 and all(c in tokens for c in word):
            words[word] = None
            if len(words) == 80:
                break
    return list(words)


def normalize_terms(base, text):
    for term in sorted(TERMS.get(base, ()), key=len, reverse=True):
        spelling = r' *'.join(map(re.escape, term))
        text = re.sub(r'(?<![a-z0-9])' + spelling + r'(?![a-z0-9])',
                      'C#' if term == 'CSharp' else term, text, flags=re.I | re.ASCII)
    if base == 'career':
        # A standalone 谈薪 bias can also turn 找老师谈心 into a salary question.
        text = re.sub(r'((?:面试通过|(?:拿到|收到)\s*Offer)\s*(?:以后|之后|后)?[，, ]*'
                      r'(?:应该|该)?(?:如何|怎么|怎样)\s*(?:[和跟与]\s*HR\s*)?)谈心',
                      r'\1谈薪', text)
    if base == 'game':
        # Paraformer may split DrawCall across scripts. Keep Chinese-only
        # homophones tied to 优化 so standalone 招考 remains unchanged.
        text = re.sub(r'(?:[招桌卓] *c *a *l *l(?![a-z0-9_])|(?:招考|卓考|桌口)(?= *优化))',
                      'DrawCall', text, flags=re.I | re.ASCII)
        text = re.sub(r'(?<![a-z0-9])i *l *二 *c *p *p(?![a-z0-9])', 'IL2CPP',
                      text, flags=re.I | re.ASCII)
    return text
