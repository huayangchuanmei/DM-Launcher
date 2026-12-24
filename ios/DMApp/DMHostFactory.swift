#if DM_HOST
import SwiftUI
import UIKit

private struct DMRoomSheet: View {
    @Environment(\.dismiss) private var dismiss
    let library: Library
    let transport: EasyTierTransport
    let host: RoomHost
    var body: some View {
        NavigationStack {
            ScrollView {
                RoomView(transport: transport, host: host).environmentObject(library).padding()
            }
            .navigationTitle("DM 联机")
            .toolbar { ToolbarItem(placement: .confirmationAction) { Button("返回游戏") { dismiss() } } }
        }
    }
}

@MainActor @objc(DMHostFactory) public final class DMHostFactory: NSObject {
    private static let library = Library()
    private static let account = MicrosoftAccount()
    private static let transport = EasyTierTransport()
    private static let host = RoomHost()

    @objc(setPlayerName:) public static func setPlayerName(_ name: String) {
        guard name.range(of: "^[A-Za-z0-9_]{1,16}$", options: .regularExpression) != nil else { return }
        library.player = name
    }

    @objc(makeWithLaunch:install:account:) public static func make(launch: @escaping (String, String, String, Int32) -> Void,
                                                                  install: @escaping (String) -> Void,
                                                                  openAccount: @escaping () -> Void) -> UIViewController {
        let root = LauncherView(nativeLaunch: launch, nativeInstall: install, nativeAccount: openAccount)
            .environmentObject(library)
            .environmentObject(Self.account)
            .environmentObject(transport)
            .environmentObject(host)
        return UIHostingController(rootView: root)
    }

    @objc(presentRoomFrom:) public static func presentRoom(from controller: UIViewController) {
        let sheet = UIHostingController(rootView: DMRoomSheet(library: library, transport: transport, host: host))
        controller.present(sheet, animated: true)
    }
}
#endif
