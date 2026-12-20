import AppKit
import UserNotifications

final class SaveNotifications: NSObject, UNUserNotificationCenterDelegate {
    static let shared = SaveNotifications()
    private let center = UNUserNotificationCenter.current()

    func install() { center.delegate = self }

    func post(_ url: URL, edited: Bool) {
        let content = UNMutableNotificationContent()
        let kind = url.pathExtension.lowercased() == "png" ? "image" : "video"
        content.title = edited ? "Edited \(kind) saved" : "Capture saved"
        content.body = url.lastPathComponent + "\nClick to show in Finder"
        content.userInfo = ["savedPath": url.path]
        let request = UNNotificationRequest(identifier: UUID().uuidString, content: content, trigger: nil)
        center.requestAuthorization(options: [.alert]) { granted, _ in
            if granted { self.center.add(request, withCompletionHandler: nil) }
        }
    }

    func userNotificationCenter(_ center: UNUserNotificationCenter, willPresent notification: UNNotification,
                                withCompletionHandler completion: @escaping (UNNotificationPresentationOptions) -> Void) {
        completion([.banner, .list])
    }

    func userNotificationCenter(_ center: UNUserNotificationCenter, didReceive response: UNNotificationResponse,
                                withCompletionHandler completion: @escaping () -> Void) {
        guard response.actionIdentifier == UNNotificationDefaultActionIdentifier,
              let path = response.notification.request.content.userInfo["savedPath"] as? String else {
            completion()
            return
        }
        DispatchQueue.main.async {
            let file = URL(fileURLWithPath: path)
            if FileManager.default.fileExists(atPath: path) {
                NSWorkspace.shared.activateFileViewerSelecting([file])
            } else if FileManager.default.fileExists(atPath: file.deletingLastPathComponent().path) {
                NSWorkspace.shared.open(file.deletingLastPathComponent())
            }
            completion()
        }
    }
}
