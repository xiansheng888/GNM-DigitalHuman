"""Build the ARM64 Unity Android plugin using the local Unity JDK and NDK."""
from pathlib import Path
from subprocess import run
import zipfile
from tempfile import TemporaryDirectory

here = Path(__file__).resolve().parent
module = here.parent/'UnityProject/Assets/HotFix/BusinessLogic/DigitalHuman'
source = module/'Editor/MobileChat~'
work = here/'AndroidChat'
work.mkdir(exist_ok=True)
player = Path(r'C:\Program Files\Unity\Hub\Editor\2022.3.62f1c1\Editor\Data\PlaybackEngines\AndroidPlayer')
fresh = TemporaryDirectory(dir=work)
classes = Path(fresh.name)
lib = 'jni/arm64-v8a/libvosk.so'
with zipfile.ZipFile(work/'vosk.aar') as z:
    z.extract(lib,work)
clang = player/'NDK/toolchains/llvm/prebuilt/windows-x86_64/bin/clang.exe'
run([clang,'--target=aarch64-linux-android26','-shared','-fPIC','-O2',source/'voice.c',
    '-L'+str((work/lib).parent),'-lvosk','-Wl,-z,defs','-o',work/'libprismvoice.so'],check=True)
run([player/'OpenJDK/bin/javac.exe','-encoding','UTF-8','-source','8','-target','8',
    '-classpath',player/'SDK/platforms/android-34/android.jar','-d',classes,source/'MobileChat.java'],check=True)
with zipfile.ZipFile(work/'classes.jar','w') as jar:
    for f in classes.rglob('*.class'):
        jar.write(f,f.relative_to(classes).as_posix())
fresh.cleanup()
with zipfile.ZipFile(module/'_Art/Plugins/Android/PrismChat.aar','w',zipfile.ZIP_DEFLATED) as aar:
    aar.writestr('AndroidManifest.xml','''<manifest xmlns:android="http://schemas.android.com/apk/res/android" package="com.prismstudio.dialogue">
    <uses-permission android:name="android.permission.INTERNET"/>
    <queries><intent><action android:name="android.intent.action.TTS_SERVICE"/></intent></queries>
</manifest>''')
    aar.write(work/'classes.jar','classes.jar')
    aar.write(work/lib,lib)
    aar.write(work/'libprismvoice.so','jni/arm64-v8a/libprismvoice.so')
    aar.write(work/'cn.zip','assets/prism-cn.zip',zipfile.ZIP_STORED)

