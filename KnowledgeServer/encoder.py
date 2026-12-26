"""CPU inference for the local BGE-small-zh-v1.5 BertModel, CLS pooling."""
import json
import numpy as np
from safetensors.numpy import load_file
from tokenizers import Tokenizer


class Encoder:
    def __init__(self, folder):
        config = json.loads((folder/'config.json').read_text('utf8'))
        self.layers = config['num_hidden_layers']
        self.heads = config['num_attention_heads']
        self.eps = config['layer_norm_eps']
        self.dim = config['hidden_size']
        self.tokens = Tokenizer.from_file(str(folder/'tokenizer.json'))
        self.tokens.enable_truncation(max_length=512)
        self.w = load_file(str(folder/'model.safetensors'))

    def norm(self, x, name):
        z = x - x.mean(-1, keepdims=True)
        return z / np.sqrt((z*z).mean(-1,keepdims=True)+self.eps)*self.w[name+'.weight']+self.w[name+'.bias']

    def dense(self,x,name):
        return x @ self.w[name+'.weight'].T + self.w[name+'.bias']

    def encode(self, text, query=False):
        if query:
            text = '为这个句子生成表示以用于检索相关文章：'+text
        ids = self.tokens.encode(text).ids
        n = len(ids)
        w = self.w
        x = self.norm(w['embeddings.word_embeddings.weight'][ids] +
                      w['embeddings.position_embeddings.weight'][:n] +
                      w['embeddings.token_type_embeddings.weight'][0], 'embeddings.LayerNorm')
        for i in range(self.layers):
            p = f'encoder.layer.{i}.'
            q,k,v = (self.dense(x,p+'attention.self.'+name).reshape(n,self.heads,-1).transpose(1,0,2)
                     for name in ('query','key','value'))
            logits = (q @ k.transpose(0,2,1)) / (q.shape[-1]**.5)
            weights = np.exp(logits - logits.max(-1,keepdims=True))
            att = ((weights / weights.sum(-1,keepdims=True)) @ v).transpose(1,0,2).reshape(n,self.dim)
            x = self.norm(x+self.dense(att,p+'attention.output.dense'),p+'attention.output.LayerNorm')
            y = self.dense(x,p+'intermediate.dense')
            # Standard tanh approximation to GELU.
            y = .5*y*(1+np.tanh(.79788456*(y+.044715*y*y*y)))
            x = self.norm(x+self.dense(y,p+'output.dense'),p+'output.LayerNorm')
        return np.ascontiguousarray(x[0]/np.linalg.norm(x[0]),dtype='<f4')
