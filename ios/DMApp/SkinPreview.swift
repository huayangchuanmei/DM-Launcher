import SwiftUI
import SceneKit
import UIKit

struct SkinPreview: UIViewRepresentable {
    let url: URL
    func makeUIView(context: Context) -> SCNView {
        let view = SCNView()
        view.allowsCameraControl = true
        view.autoenablesDefaultLighting = false
        view.backgroundColor = .clear
        return view
    }
    func updateUIView(_ view: SCNView, context: Context) {
        guard context.coordinator.url != url else { return }
        context.coordinator.url = url
        view.scene = scene()
    }
    final class Coordinator { var url: URL? }
    func makeCoordinator() -> Coordinator { Coordinator() }

    private func scene() -> SCNScene {
        let scene = SCNScene()
        guard let texture = UIImage(contentsOfFile: url.path)?.cgImage else { return scene }
        let legacy = texture.height == 32
        func material(_ x: Int, _ y: Int, _ w: Int, _ h: Int, overlay: Bool) -> SCNMaterial {
            let m = SCNMaterial()
            let rect = CGRect(x: CGFloat(x), y: CGFloat(y), width: CGFloat(w), height: CGFloat(h))
            if let face = texture.cropping(to: rect) {
                m.diffuse.contents = UIImage(cgImage: face)
            } else { m.diffuse.contents = UIColor.clear }
            m.diffuse.magnificationFilter = .nearest
            m.diffuse.minificationFilter = .nearest
            m.lightingModel = .lambert
            m.isDoubleSided = false
            if overlay { m.blendMode = .alpha; m.writesToDepthBuffer = false }
            return m
        }
        func part(_ x: Int, _ y: Int, _ w: Int, _ h: Int, _ d: Int,
                  position: SCNVector3, overlay: Bool = false) {
            let extra: CGFloat = overlay ? 0.5 : 0
            let box = SCNBox(width: CGFloat(w) + extra, height: CGFloat(h) + extra,
                             length: CGFloat(d) + extra, chamferRadius: 0)
            box.materials = [
                material(x + d, y + d, w, h, overlay: overlay),
                material(x, y + d, d, h, overlay: overlay),
                material(x + d + w + d, y + d, w, h, overlay: overlay),
                material(x + d + w, y + d, d, h, overlay: overlay),
                material(x + d, y, w, d, overlay: overlay),
                material(x + d + w, y, w, d, overlay: overlay)
            ]
            let node = SCNNode(geometry: box)
            node.position = position
            scene.rootNode.addChildNode(node)
        }
        part(0, 0, 8, 8, 8, position: SCNVector3(0, 12, 0))
        part(16, 16, 8, 12, 4, position: SCNVector3(0, 2, 0))
        part(40, 16, 4, 12, 4, position: SCNVector3(-6, 2, 0))
        part(legacy ? 40 : 32, legacy ? 16 : 48, 4, 12, 4, position: SCNVector3(6, 2, 0))
        part(0, 16, 4, 12, 4, position: SCNVector3(-2, -10, 0))
        part(legacy ? 0 : 16, legacy ? 16 : 48, 4, 12, 4, position: SCNVector3(2, -10, 0))
        part(32, 0, 8, 8, 8, position: SCNVector3(0, 12, 0), overlay: true)
        if !legacy {
            part(16, 32, 8, 12, 4, position: SCNVector3(0, 2, 0), overlay: true)
            part(40, 32, 4, 12, 4, position: SCNVector3(-6, 2, 0), overlay: true)
            part(48, 48, 4, 12, 4, position: SCNVector3(6, 2, 0), overlay: true)
            part(0, 32, 4, 12, 4, position: SCNVector3(-2, -10, 0), overlay: true)
            part(0, 48, 4, 12, 4, position: SCNVector3(2, -10, 0), overlay: true)
        }
        let camera = SCNNode()
        camera.camera = SCNCamera()
        camera.camera?.usesOrthographicProjection = true
        camera.camera?.orthographicScale = 22
        camera.position = SCNVector3(10, 6, 45)
        camera.look(at: SCNVector3(0, 1, 0))
        scene.rootNode.addChildNode(camera)
        let light = SCNNode()
        light.light = SCNLight()
        light.light?.type = .ambient
        light.light?.intensity = 900
        scene.rootNode.addChildNode(light)
        return scene
    }
}
