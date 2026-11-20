// Taptic Engine feedback for Repair Town (called from Haptics.cs through DllImport "__Internal").
#import <UIKit/UIKit.h>

extern "C" void RT_HapticSelection(void)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        UISelectionFeedbackGenerator *generator = [[UISelectionFeedbackGenerator alloc] init];
        [generator selectionChanged];
    });
}

extern "C" void RT_HapticImpact(int style)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        UIImpactFeedbackStyle feedback = style <= 0 ? UIImpactFeedbackStyleLight : (style == 1 ? UIImpactFeedbackStyleMedium : UIImpactFeedbackStyleHeavy);
        UIImpactFeedbackGenerator *generator = [[UIImpactFeedbackGenerator alloc] initWithStyle:feedback];
        [generator impactOccurred];
    });
}

extern "C" void RT_HapticSuccess(void)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        UINotificationFeedbackGenerator *generator = [[UINotificationFeedbackGenerator alloc] init];
        [generator notificationOccurred:UINotificationFeedbackTypeSuccess];
    });
}
