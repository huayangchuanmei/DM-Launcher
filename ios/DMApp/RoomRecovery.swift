import Foundation

struct RoomRecovery {
    enum Step: Equatable { case online, recovered, wait, restart, paused }
    private let delays: [TimeInterval] = [15, 24, 45]
    private var due: TimeInterval?
    private var healthySince: TimeInterval?
    private(set) var attempts = 0
    private(set) var paused = false
    init() {}
    mutating func observe(online: Bool, now: TimeInterval) -> Step {
        if online {
            let recovered = due != nil
            paused = false
            due = nil
            if healthySince == nil { healthySince = now }
            if let healthySince, now - healthySince >= 30 { attempts = 0 }
            return recovered ? .recovered : .online
        }
        healthySince = nil
        if paused { return .paused }
        if due == nil { due = now + delays[min(attempts, delays.count - 1)] }
        guard let due, now >= due else { return .wait }
        if attempts >= delays.count { paused = true; return .paused }
        attempts += 1
        self.due = now + (attempts == delays.count ? 30 : delays[attempts])
        return .restart
    }
    mutating func retry() {
        paused = false
        attempts = 0
        due = 0
    }
    func secondsLeft(now: TimeInterval) -> Int { Int(max(0, ceil((due ?? now) - now))) }
}
