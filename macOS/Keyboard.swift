import Foundation
import IOKit.hid
import CoreGraphics

// IBM/Silitek 04B3:300A, consumer collection. IOKit may pass the report ID separately.
struct KeyEdges {
    private var held: UInt8 = 0
    mutating func press(id: UInt32, bytes: UnsafeBufferPointer<UInt8>) -> [Int] {
        guard id == 3, bytes.count == 3 || (bytes.count == 4 && bytes[0] == 3) else { return [] }
        let aux = bytes[bytes.count - 2] & 0x3f
        let now = aux | ((bytes[bytes.count - 1] & 4) << 4)
        let down = now & ~held
        held = now
        return (1...7).filter { down & (1 << ($0 - 1)) != 0 }
    }
}

final class Keyboard: ObservableObject {
    @Published private(set) var status = "等待连接键盘"
    @Published private(set) var listening = false
    @Published private(set) var needsAccess = false
    private var manager: IOHIDManager?
    private var devices: [UnsafeMutableRawPointer: KeyEdges] = [:]
    private var mailHeld = Set<UnsafeMutableRawPointer>()
    var pressed: ((Int) -> Void)?

    func start(request: Bool = false) {
        stop()
        if request && !CGPreflightListenEventAccess() { _ = CGRequestListenEventAccess() }
        needsAccess = !CGPreflightListenEventAccess()
        guard !needsAccess else { status = "需要输入监控权限"; return }
        let hub = IOHIDManagerCreate(kCFAllocatorDefault, 0)
        manager = hub
        let match: [String: Int] = [kIOHIDVendorIDKey: 0x04B3, kIOHIDProductIDKey: 0x300A,
                                    kIOHIDDeviceUsagePageKey: 0x0C]
        IOHIDManagerSetDeviceMatching(hub, match as CFDictionary)
        let context = Unmanaged.passUnretained(self).toOpaque()
        IOHIDManagerRegisterDeviceMatchingCallback(hub, { ctx, result, _, device in
            guard let ctx else { return }
            let keyboard = Unmanaged<Keyboard>.fromOpaque(ctx).takeUnretainedValue()
            guard result == kIOReturnSuccess else { keyboard.status = "键盘连接失败，请重新连接"; return }
            let handle = Unmanaged.passUnretained(device).toOpaque()
            keyboard.devices[handle] = KeyEdges()
            keyboard.listening = true
            keyboard.status = "键盘已连接"
        }, context)
        IOHIDManagerRegisterDeviceRemovalCallback(hub, { ctx, _, _, device in
            guard let ctx else { return }
            let keyboard = Unmanaged<Keyboard>.fromOpaque(ctx).takeUnretainedValue()
            let handle = Unmanaged.passUnretained(device).toOpaque()
            keyboard.devices.removeValue(forKey: handle)
            keyboard.mailHeld.remove(handle)
            if keyboard.devices.isEmpty {
                keyboard.listening = false
                keyboard.status = "等待连接键盘"
            }
        }, context)
        IOHIDManagerRegisterInputReportCallback(hub, { ctx, result, sender, _, id, data, length in
            guard let ctx, let sender, result == kIOReturnSuccess, id == 3, length == 3 || length == 4 else { return }
            let keyboard = Unmanaged<Keyboard>.fromOpaque(ctx).takeUnretainedValue()
            let report = UnsafeBufferPointer(start: data, count: length)
            for key in keyboard.devices[sender]?.press(id: id, bytes: report) ?? [] { keyboard.pressed?(key) }
        }, context)
        // Mail is a standard consumer control (AL Email Reader).
        IOHIDManagerSetInputValueMatching(hub, [kIOHIDElementUsagePageKey: 0x0C,
                                               kIOHIDElementUsageKey: 0x018A] as CFDictionary)
        IOHIDManagerRegisterInputValueCallback(hub, { ctx, result, _, value in
            guard let ctx, result == kIOReturnSuccess else { return }
            let device = IOHIDElementGetDevice(IOHIDValueGetElement(value))
            let keyboard = Unmanaged<Keyboard>.fromOpaque(ctx).takeUnretainedValue()
            let handle = Unmanaged.passUnretained(device).toOpaque()
            if IOHIDValueGetIntegerValue(value) == 0 { keyboard.mailHeld.remove(handle) }
            else if keyboard.mailHeld.insert(handle).inserted { keyboard.pressed?(0) }
        }, context)
        status = "等待连接键盘"
        IOHIDManagerScheduleWithRunLoop(hub, CFRunLoopGetMain(), CFRunLoopMode.commonModes.rawValue)
        let result = IOHIDManagerOpen(hub, 0)
        if result != kIOReturnSuccess {
            stop()
            status = "无法打开设备（\(result)），请检查输入监控权限"
        }
    }

    func stop() {
        guard let hub = manager else { return }
        IOHIDManagerUnscheduleFromRunLoop(hub, CFRunLoopGetMain(), CFRunLoopMode.commonModes.rawValue)
        IOHIDManagerClose(hub, 0)
        manager = nil
        devices.removeAll()
        mailHeld.removeAll()
        listening = false
    }

    deinit { stop() }
}
