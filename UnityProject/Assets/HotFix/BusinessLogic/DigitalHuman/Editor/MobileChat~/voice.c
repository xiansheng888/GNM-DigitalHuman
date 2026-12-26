#include <jni.h>
extern void vosk_set_log_level(int);
extern void* vosk_model_new(const char*);
extern void* vosk_recognizer_new(void*,float);
extern int vosk_recognizer_accept_waveform(void*,const char*,int);
extern const char* vosk_recognizer_final_result(void*);
extern void vosk_recognizer_free(void*);

// Calls are serialized by MobileChat.transcribe. Keep one model for the process lifetime.
JNIEXPORT jstring JNICALL Java_com_prismstudio_MobileChat_decode(JNIEnv* env,jclass cls,jstring path,jbyteArray pcm){
    static void* model;
    if(!model){
        const char* dir=(*env)->GetStringUTFChars(env,path,NULL);
        vosk_set_log_level(-1);
        model=vosk_model_new(dir);
        (*env)->ReleaseStringUTFChars(env,path,dir);
    }
    if(!model)return NULL;
    void* rec=vosk_recognizer_new(model,16000.0f);
    if(!rec)return NULL;
    int size=(*env)->GetArrayLength(env,pcm);
    jbyte* bytes=(*env)->GetByteArrayElements(env,pcm,NULL);
    int ok=vosk_recognizer_accept_waveform(rec,(char*)bytes,size);
    (*env)->ReleaseByteArrayElements(env,pcm,bytes,JNI_ABORT);
    jstring result=ok<0?NULL:(*env)->NewStringUTF(env,vosk_recognizer_final_result(rec));
    vosk_recognizer_free(rec);
    return result;
}
