#import <UIKit/UIKit.h>

extern "C" {
    void AmazingBricks_ShareText(const char* subject, const char* message) {
        NSString* msgStr = message ? [NSString stringWithUTF8String:message] : @"";
        NSString* subjStr = subject ? [NSString stringWithUTF8String:subject] : @"AMAZING BRICKS";

        dispatch_async(dispatch_get_main_queue(), ^{
            UIViewController* rootVC = nil;
            if (@available(iOS 13.0, *)) {
                for (UIWindowScene* scene in [UIApplication sharedApplication].connectedScenes) {
                    if (scene.activationState == UISceneActivationStateForegroundActive) {
                        for (UIWindow* window in scene.windows) {
                            if (window.isKeyWindow) {
                                rootVC = window.rootViewController;
                                break;
                            }
                        }
                    }
                    if (rootVC != nil) break;
                }
            }
            if (rootVC == nil) {
                rootVC = [UIApplication sharedApplication].delegate.window.rootViewController;
            }
            if (rootVC == nil) {
                return;
            }

            UIActivityViewController* activityVC =
                [[UIActivityViewController alloc] initWithActivityItems:@[msgStr] applicationActivities:nil];
            [activityVC setValue:subjStr forKey:@"subject"];

            if (UI_USER_INTERFACE_IDIOM() == UIUserInterfaceIdiomPad) {
                activityVC.popoverPresentationController.sourceView = rootVC.view;
                activityVC.popoverPresentationController.sourceRect =
                    CGRectMake(rootVC.view.bounds.size.width * 0.5, rootVC.view.bounds.size.height * 0.75, 1, 1);
            }

            [rootVC presentViewController:activityVC animated:YES completion:nil];
        });
    }
}
