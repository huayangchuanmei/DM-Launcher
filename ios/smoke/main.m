#import <UIKit/UIKit.h>
#include <jni.h>
#include <dlfcn.h>

static NSString *probe(void) {
    NSString *root = NSBundle.mainBundle.bundlePath;
    NSString *home = [root stringByAppendingPathComponent:@"zero"];
    setenv("JAVA_HOME", home.fileSystemRepresentation, 1);
    NSString *path = [home stringByAppendingPathComponent:@"lib/server/libjvm.dylib"];
    fprintf(stderr, "[DM] stage=dlopen path=%s\n", path.UTF8String);
    dlerror();
    void *lib = dlopen(path.fileSystemRepresentation, RTLD_NOW | RTLD_GLOBAL);
    if (!lib) {
        const char *err = dlerror();
        return err ? [NSString stringWithFormat:@"dlopen failed: %s", err] : @"dlopen failed: unknown error";
    }
    fprintf(stderr, "[DM] stage=dlsym symbol=JNI_CreateJavaVM\n");
    dlerror();
    jint (*create)(JavaVM **, void **, void *) = dlsym(lib, "JNI_CreateJavaVM");
    if (!create) {
        const char *err = dlerror();
        return err ? [NSString stringWithFormat:@"JNI_CreateJavaVM missing: %s", err] : @"JNI_CreateJavaVM missing";
    }
    NSArray *flags = @[@"-Xint", @"-Xms32m", @"-Xmx256m", @"-XX:-UseCompressedClassPointers",
        [@"-Djava.home=" stringByAppendingString:home],
        [@"-Djava.class.path=" stringByAppendingString:[root stringByAppendingPathComponent:@"probe.jar"]],
        [@"-Djava.io.tmpdir=" stringByAppendingString:NSTemporaryDirectory()]];
    JavaVMOption options[7] = {0};
    for (NSUInteger i=0; i<flags.count; i++) options[i].optionString = (char *)[flags[i] UTF8String];
    JavaVMInitArgs args = {JNI_VERSION_1_8, (jint)flags.count, options, JNI_FALSE};
    JavaVM *vm = NULL;
    JNIEnv *env = NULL;
    fprintf(stderr, "[DM] stage=JNI_CreateJavaVM\n");
    jint rc = create(&vm, (void **)&env, &args);
    if (rc != JNI_OK) return [NSString stringWithFormat:@"JNI_CreateJavaVM failed (%d)", rc];
    if (!env) return @"JNI_CreateJavaVM returned NULL JNIEnv";
    fprintf(stderr, "[DM] stage=FindClass class=dm/JarProbe\n");
    jclass cls = (*env)->FindClass(env, "dm/JarProbe");
    NSString *mode = [NSString stringWithContentsOfFile:[root stringByAppendingPathComponent:@"probe-mode"] encoding:NSUTF8StringEncoding error:nil];
    BOOL interpreter = [mode hasPrefix:@"interpreter"];
    jmethodID run = cls ? (*env)->GetStaticMethodID(env, cls, interpreter ? "runInterpreter" : "run", "(Ljava/lang/String;)V") : NULL;
    if (run) {
        NSString *jarPath = [root stringByAppendingPathComponent:@"example.jar"];
        fprintf(stderr, "[DM] stage=CallStaticVoidMethod jar=%s\n", jarPath.UTF8String);
        jstring jar = (*env)->NewStringUTF(env, jarPath.UTF8String);
        if (jar) (*env)->CallStaticVoidMethod(env, cls, run, jar);
    }
    if ((*env)->ExceptionCheck(env)) {
        (*env)->ExceptionDescribe(env);
        (*env)->ExceptionClear(env);
        return @"Java exception. See console.";
    }
    if (!cls) return @"Missing class dm/JarProbe";
    return run ? (interpreter ? @"PASS   Java 8 interpreter + external JAR" : @"PASS   Java 8 Zero + external JAR") : @"Missing method dm/JarProbe.run";
}

@interface DMApp : UIResponder <UIApplicationDelegate>
@property(nonatomic,strong) UIWindow *window;
@end
@implementation DMApp
- (BOOL)application:(UIApplication *)app didFinishLaunchingWithOptions:(NSDictionary *)options {
    self.window = [[UIWindow alloc] initWithFrame:UIScreen.mainScreen.bounds];
    UIViewController *vc = [UIViewController new];
    UILabel *label = [[UILabel alloc] initWithFrame:vc.view.bounds];
    label.autoresizingMask = UIViewAutoresizingFlexibleWidth | UIViewAutoresizingFlexibleHeight;
    label.textAlignment = NSTextAlignmentCenter;
    label.numberOfLines = 0;
    label.backgroundColor = UIColor.systemBackgroundColor;
    label.text = @"DM   /   Starting Java 8 Zero";
    [vc.view addSubview:label];
    self.window.rootViewController = vc;
    [self.window makeKeyAndVisible];
    NSThread *thread = [[NSThread alloc] initWithBlock:^{
        @autoreleasepool {
            NSString *result = probe();
            fprintf(stderr, "[DM] %s\n", result.UTF8String);
            dispatch_async(dispatch_get_main_queue(), ^{ label.text = result; });
        }
    }];
    thread.stackSize = 4*1024*1024;
    [thread start];
    return YES;
}
@end
int main(int argc, char **argv) {
    @autoreleasepool { return UIApplicationMain(argc, argv, nil, NSStringFromClass(DMApp.class)); }
}
