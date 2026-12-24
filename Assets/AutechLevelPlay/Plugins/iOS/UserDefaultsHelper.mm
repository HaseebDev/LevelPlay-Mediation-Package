#import <Foundation/Foundation.h>

// Removes NSUserDefaults values from C#. Used on iOS to clear the IAB TCF
// (IABTCF_*) consent values an earlier version of the game left behind.
extern "C" {
    void _RemoveUserDefault(const char* key) {
        if (key == NULL) {
            return;
        }

        NSString* nsKey = [NSString stringWithUTF8String:key];
        NSUserDefaults* defaults = [NSUserDefaults standardUserDefaults];
        [defaults removeObjectForKey:nsKey];
        [defaults synchronize];
    }
}
