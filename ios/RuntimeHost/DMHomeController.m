#import "DMHomeController.h"
#import "LauncherMenuViewController.h"
#import "LauncherNavigationController.h"
#import "DMHost-Swift.h"
#import "AccountListViewController.h"
#import "authenticator/BaseAuthenticator.h"
#import "LauncherPreferences.h"
#include <stdlib.h>

@interface LauncherNavigationController (DMHost)
- (void)dmLaunchProfile:(NSString *)name version:(NSString *)version identifier:(NSString *)identifier;
@end

@implementation DMHomeController
- (void)closeAccountList {
    [self dismissViewControllerAnimated:YES completion:nil];
}

- (void)showAccountList {
    if (self.presentedViewController) return;
    AccountListViewController *accounts = [AccountListViewController new];
    accounts.whenDelete = ^(NSString *name) {
        if ([name isEqualToString:getPrefObject(@"internal.selected_account")]) {
            BaseAuthenticator.current = nil;
            setPrefObject(@"internal.selected_account", @"");
        }
    };
    accounts.whenItemSelected = ^{
        NSString *name = BaseAuthenticator.current.authData[@"username"];
        if (name) {
            setPrefObject(@"internal.selected_account", name);
            [DMHostFactory setPlayerName:name];
        }
    };
    accounts.navigationItem.title = @"游戏账号";
    accounts.navigationItem.leftBarButtonItem = [[UIBarButtonItem alloc]
        initWithBarButtonSystemItem:UIBarButtonSystemItemClose target:self action:@selector(closeAccountList)];
    UINavigationController *nav = [[UINavigationController alloc] initWithRootViewController:accounts];
    nav.modalPresentationStyle = UIModalPresentationFormSheet;
    [self presentViewController:nav animated:YES completion:nil];
}
- (NSString *)title { return @"启动"; }
- (NSString *)imageName { return @"MenuProfiles"; }

- (void)viewWillAppear:(BOOL)animated {
    [super viewWillAppear:animated];
    [self.navigationController setToolbarHidden:YES animated:animated];
    [self.navigationController setNavigationBarHidden:YES animated:animated];
}

- (void)viewWillDisappear:(BOOL)animated {
    [super viewWillDisappear:animated];
    [self.navigationController setToolbarHidden:NO animated:animated];
    [self.navigationController setNavigationBarHidden:NO animated:animated];
}

- (void)viewDidLoad {
    [super viewDidLoad];
    NSString *player = BaseAuthenticator.current.authData[@"username"];
    if (player) [DMHostFactory setPlayerName:player];
    self.title = @"DM Launcher";
    __weak DMHomeController *weakSelf = self;
    UIViewController *child = [DMHostFactory makeWithLaunch:^(NSString *name, NSString *version, NSString *identifier, int32_t port) {
        DMHomeController *self = weakSelf;
        if (!self) return;
        if (BaseAuthenticator.current == nil) { [self showAccountList]; return; }
        NSString *player = BaseAuthenticator.current.authData[@"username"];
        if (player) [DMHostFactory setPlayerName:player];
        if (port > 0 && port <= 65535) setenv("DM_JOIN_PORT", [[NSString stringWithFormat:@"%d", port] UTF8String], 1);
        else unsetenv("DM_JOIN_PORT");
        LauncherNavigationController *navigation = (LauncherNavigationController *)self.navigationController;
        if ([navigation isKindOfClass:LauncherNavigationController.class]) {
            [navigation dmLaunchProfile:name version:version identifier:identifier];
        }
    } install:^(NSString *path) {
        DMHomeController *self = weakSelf;
        LauncherNavigationController *navigation = (LauncherNavigationController *)self.navigationController;
        if ([navigation isKindOfClass:LauncherNavigationController.class]) {
            [navigation enterModInstallerWithPath:path hitEnterAfterWindowShown:NO];
        }
    } account:^{
        [weakSelf showAccountList];
    }];
    [self addChildViewController:child];
    child.view.translatesAutoresizingMaskIntoConstraints = NO;
    [self.view addSubview:child.view];
    [NSLayoutConstraint activateConstraints:@[
        [child.view.leadingAnchor constraintEqualToAnchor:self.view.leadingAnchor],
        [child.view.trailingAnchor constraintEqualToAnchor:self.view.trailingAnchor],
        [child.view.topAnchor constraintEqualToAnchor:self.view.topAnchor],
        [child.view.bottomAnchor constraintEqualToAnchor:self.view.bottomAnchor]
    ]];
    [child didMoveToParentViewController:self];
}
@end
