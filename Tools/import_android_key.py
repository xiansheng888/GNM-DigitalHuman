"""One-time provisioning to one explicitly named, USB-authorized Prism installation."""
import os
import subprocess
import sys
from pathlib import Path

from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import padding, rsa

if len(sys.argv)!=2:
    raise SystemExit("Usage: python Tools/import_android_key.py DEVICE_SERIAL")
adb = Path(r'C:\Program Files\Unity\Hub\Editor\2022.3.62f1c1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe')
folder = "/sdcard/Android/data/com.prismstudio.portrait/files/"
key = os.environ["DEEPSEEK_API_KEY"].strip().encode()
if not key.startswith(b"sk-"):
    raise SystemExit("Missing or invalid DEEPSEEK_API_KEY")
env = dict(os.environ)
env.pop("DEEPSEEK_API_KEY",None)
cmd = [str(adb),"-s",sys.argv[1]]
def call(*args,blob=None):
    return subprocess.run(cmd+list(args),env=env,input=blob,capture_output=True,check=True).stdout
def call_usb_serial():
    return subprocess.check_output([str(adb),"-d","get-serialno"],env=env).strip()
if call("get-state").strip()!=b"device" or call("get-serialno").strip()!=call_usb_serial():
    raise SystemExit("Connect the target phone with USB")
public = serialization.load_der_public_key(call("exec-out","cat",folder+"import.pub"))
if not isinstance(public,rsa.RSAPublicKey) or public.key_size!=2048:
    raise SystemExit("Unexpected Android public key")
sealed = public.encrypt(key,padding.OAEP(mgf=padding.MGF1(hashes.SHA1()),algorithm=hashes.SHA256(),label=None))
call("shell","-T","cat > "+folder+"import.tmp",blob=sealed)
if sealed!=call("exec-out","cat",folder+"import.tmp"):
    raise SystemExit("Encrypted transfer incomplete")
call("shell","mv",folder+"import.tmp",folder+"import.bin")
print("Transferred encrypted credential for this installation only.")

