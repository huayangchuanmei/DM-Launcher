#import <Foundation/Foundation.h>

// Leave system library loading and signature validation to iOS.
void init_hookFunctions(void) {}

void handle_fatal_exit(int code) {
    NSLog(@"DM runtime terminated with code %d", code);
}
