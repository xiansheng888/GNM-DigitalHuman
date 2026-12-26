"""Extract only the ARM64 C++ runtime and notice from Google's NDK r28c."""
import io,zipfile,subprocess,re
from pathlib import Path
URL='https://dl.google.com/android/repository/android-ndk-r28c-windows.zip'
class NdkArchive(io.RawIOBase):
    def __init__(self):
        data=subprocess.check_output(['curl.exe','-fsSI','--max-time','30',URL]).decode()
        self.size=int(re.search(r'(?im)^content-length: (\d+)',data)[1])
        self.pos=self.start=0
        self.data=b''
    def seekable(self):return True
    def seek(self,offset,whence=0):
        self.pos=[0,self.pos,self.size][whence]+offset
        return self.pos
    def tell(self):return self.pos
    def read(self,n=-1):
        end=self.size if n<0 else min(self.pos+n,self.size)
        if self.pos>=end:return b''
        if not (self.start<=self.pos and self.start+len(self.data)>=end):
            self.start=max(0,self.pos-1024)
            last=min(self.size,end+65536)-1
            self.data=subprocess.check_output(['curl.exe','-fsSL','--retry','2','--max-time','100','--max-filesize','16000000','--range',f'{self.start}-{last}',URL])
            if len(self.data)!=last+1-self.start:raise IOError('HTTP range not honored')
        data=self.data[self.pos-self.start:end-self.start]
        self.pos=end
        return data
with zipfile.ZipFile(NdkArchive()) as z:
    for name in ['toolchains/llvm/prebuilt/windows-x86_64/sysroot/usr/lib/aarch64-linux-android/libc++_shared.so','NOTICE','source.properties']:
        data=z.read('android-ndk-r28c/'+name)
        print(name,len(data),flush=True)
        (Path(__file__).resolve().parents[1]/'Models'/('r28c-'+Path(name).name)).write_bytes(data)

