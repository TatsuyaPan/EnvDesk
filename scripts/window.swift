import CoreGraphics
import Foundation
let pid=Int(CommandLine.arguments[1])!
let windows=CGWindowListCopyWindowInfo([.optionOnScreenOnly,.excludeDesktopElements],kCGNullWindowID) as! [[String:Any]]
let visible=windows.contains { item in
    guard (item["kCGWindowOwnerPID"] as? Int)==pid,
          let rect=item["kCGWindowBounds"] as? [String:Any],
          let width=rect["Width"] as? Int, let height=rect["Height"] as? Int,
          width>=900 && height>=500 else {return false}
    print("Window visible \(width) × \(height)")
    return true
}
if !visible {exit(1)}
