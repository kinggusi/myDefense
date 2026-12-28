#import <Foundation/Foundation.h>
#import <Security/Security.h>
#include <stdlib.h>
#include <string.h>

static NSMutableDictionary *MDQuery(const char *scope) {
    if (!scope || strlen(scope) != 64) return nil;
    NSString *account = [NSString stringWithUTF8String:scope];
    NSCharacterSet *invalid = [[NSCharacterSet characterSetWithCharactersInString:@"0123456789abcdef"] invertedSet];
    if (!account || [account rangeOfCharacterFromSet:invalid].location != NSNotFound) return nil;
    NSString *bundle = [[NSBundle mainBundle] bundleIdentifier];
    if (!bundle.length) return nil;
    return [@{(__bridge id)kSecClass:(__bridge id)kSecClassGenericPassword,
        (__bridge id)kSecAttrService:[bundle stringByAppendingString:@".mydefense.account.v1"],
        (__bridge id)kSecAttrAccount:account,
        (__bridge id)kSecAttrSynchronizable:@NO} mutableCopy];
}

extern "C" int MDAccountRead(const char *scope, void **bytes, int *length) {
    if (!bytes || !length) return -1;
    *bytes = NULL; *length = 0;
    @autoreleasepool {
        NSMutableDictionary *query = MDQuery(scope);
        if (!query) return -1;
        query[(__bridge id)kSecReturnData] = @YES;
        query[(__bridge id)kSecMatchLimit] = (__bridge id)kSecMatchLimitOne;
        CFTypeRef result = NULL;
        OSStatus status = SecItemCopyMatching((__bridge CFDictionaryRef)query, &result);
        if (status == errSecItemNotFound) return 0;
        if (status != errSecSuccess || !result) { if (result) CFRelease(result); return -1; }
        if (CFGetTypeID(result) != CFDataGetTypeID()) { CFRelease(result); return -1; }
        CFDataRef data = (CFDataRef)result;
        CFIndex size = CFDataGetLength(data);
        if (size <= 0 || size > 65536) { CFRelease(result); return -1; }
        void *copy = malloc((size_t)size);
        if (!copy) { CFRelease(result); return -1; }
        memcpy(copy, CFDataGetBytePtr(data), (size_t)size);
        CFRelease(result); *bytes = copy; *length = (int)size; return 1;
    }
}

extern "C" int MDAccountWrite(const char *scope, const void *bytes, int length) {
    if (!bytes || length <= 0 || length > 65536) return -1;
    @autoreleasepool {
        NSMutableDictionary *query = MDQuery(scope);
        if (!query) return -1;
        // Checking accessibility first prevents a locked/corrupt existing item from being replaced.
        void *previous = NULL; int previousLength = 0;
        int priorStatus = MDAccountRead(scope, &previous, &previousLength);
        if (previous) { memset(previous, 0, (size_t)previousLength); free(previous); }
        if (priorStatus < 0) return -1;
        NSData *data = [NSData dataWithBytes:bytes length:(NSUInteger)length];
        NSDictionary *attributes = @{(__bridge id)kSecValueData:data,
            (__bridge id)kSecAttrAccessible:(__bridge id)kSecAttrAccessibleWhenUnlockedThisDeviceOnly};
        OSStatus status;
        if (priorStatus == 1) status = SecItemUpdate((__bridge CFDictionaryRef)query, (__bridge CFDictionaryRef)attributes);
        else {
            [query addEntriesFromDictionary:attributes];
            status = SecItemAdd((__bridge CFDictionaryRef)query, NULL);
            // Another writer is unexpected; preserve its credential rather than overwrite it.
        }
        return status == errSecSuccess ? 1 : -1;
    }
}

extern "C" void MDAccountFree(void *bytes, int length) {
    if (!bytes) return;
    if (length > 0 && length <= 65536) {
        volatile unsigned char *cursor = (volatile unsigned char *)bytes;
        for (int i = 0; i < length; ++i) cursor[i] = 0;
    }
    free(bytes);
}
