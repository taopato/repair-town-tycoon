#import <Foundation/Foundation.h>

extern "C" bool RT_IsTestFlight()
{
    NSURL *url = [[NSBundle mainBundle] appStoreReceiptURL];
    return url != nil && [[url lastPathComponent] isEqualToString:@"sandboxReceipt"];
}
