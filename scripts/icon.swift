import AppKit
let url = URL(fileURLWithPath:"build/EnvDesk.iconset")
try FileManager.default.createDirectory(at:url,withIntermediateDirectories:true)
func png(_ n:Int, _ inset:CGFloat)->Data{
    let map=NSBitmapImageRep(bitmapDataPlanes:nil,pixelsWide:n,pixelsHigh:n,bitsPerSample:8,samplesPerPixel:4,hasAlpha:true,isPlanar:false,colorSpaceName:.deviceRGB,bytesPerRow:0,bitsPerPixel:0)!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current=NSGraphicsContext(bitmapImageRep:map)!
    let transform=NSAffineTransform()
    transform.scale(by:CGFloat(n)/1024)
    transform.translateX(by:inset,yBy:inset)
    transform.scale(by:(1024-inset*2)/1024)
    transform.concat()
    let shape=NSBezierPath(roundedRect:NSRect(x:0,y:0,width:1024,height:1024),xRadius:228,yRadius:228)
    let start=NSColor(srgbRed:0.30,green:0.53,blue:1,alpha:1)
    let end=NSColor(srgbRed:0.13,green:0.25,blue:0.85,alpha:1)
    NSGradient(starting:start,ending:end)!.draw(in:shape,angle:-60)
    let line=NSBezierPath()
    line.lineWidth=91
    line.lineCapStyle = .round
    line.lineJoinStyle = .round
    line.move(to:NSPoint(x:265,y:733))
    line.line(to:NSPoint(x:483,y:515))
    line.line(to:NSPoint(x:265,y:297))
    line.move(to:NSPoint(x:526,y:297))
    line.line(to:NSPoint(x:761,y:297))
    NSColor.white.setStroke()
    line.stroke()
    NSGraphicsContext.restoreGraphicsState()
    return map.representation(using:.png,properties:[:])!
}
for n in [16,32,128,256,512] {
    for scale in [1,2]{
        let name="icon_\(n)x\(n)"+(scale==2 ? "@2x":"")+".png"
        try png(n*scale,94).write(to:url.appendingPathComponent(name))
    }
}
var ico=Data([0,0,1,0,5,0]), payload=Data()
func number(_ input:Int)->Data {
    var n=UInt32(input).littleEndian
    return Data(bytes:&n,count:4)
}
for n in [16,32,48,128,256] {
    let image=png(n,0)
    let size=UInt8(n%256)
    ico.append(contentsOf:[size,size,0,0,1,0,32,0])
    ico.append(number(image.count))
    ico.append(number(86+payload.count))
    payload.append(image)
}
ico.append(payload)
try ico.write(to:URL(fileURLWithPath:"src/EnvDesk.ico"))
