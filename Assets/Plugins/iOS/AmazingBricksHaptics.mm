// Amazing Bricks — minimal iOS haptics bridge (no third-party dependencies).
// Called from HapticsManager.cs via [DllImport("__Internal")].
#import <UIKit/UIKit.h>

extern "C" void _AmazingBricksImpact(int style)
{
    if (@available(iOS 10.0, *))
    {
        UIImpactFeedbackStyle s = UIImpactFeedbackStyleLight;
        if (style == 1) s = UIImpactFeedbackStyleMedium;
        else if (style >= 2) s = UIImpactFeedbackStyleHeavy;

        UIImpactFeedbackGenerator *generator = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
        [generator prepare];
        [generator impactOccurred];
    }
}
