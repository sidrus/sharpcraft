from block_materials.sbs import Graph, GraphOutput, Instance
from block_materials.signals import fill, generate

RELIEF_DEPTH = 0.004


def build_water() -> Graph:
    graph = Graph("water")

    swell = generate(graph, Instance("noise_perlin_noise", "perlin_noise", parameters={"scale": 3}))
    ripples = generate(graph, Instance("noise_perlin_noise", "perlin_noise", parameters={"scale": 9}))
    height = (
        swell.scaled(0.6)
        .added(ripples.warped(swell, 2.0).scaled(0.4))
        .blurred(2.0)
        .through(Instance("auto_levels", "auto_levels", outputs=("Output",), primary_input="Input"))
    )
    base_color = fill(graph, (0.05, 0.17, 0.24)).mixed(fill(graph, (0.09, 0.27, 0.34)), height)

    base_color.publish(GraphOutput("basecolor", "baseColor", grayscale=False))
    height.publish(GraphOutput("height", "height"))
    fill(graph, (0.04, 0.04, 0.04)).publish(GraphOutput("roughness", "roughness"))
    fill(graph, (1.0, 1.0, 1.0)).publish(GraphOutput("ambientocclusion", "ambientOcclusion"))
    return graph
