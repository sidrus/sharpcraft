from block_materials.sbs import Graph, GraphOutput, Instance
from block_materials.signals import fill, generate

RELIEF_DEPTH = 0.04
BODY_SMOOTHING = 1.0


def build_stone() -> Graph:
    graph = Graph("stone")

    macro = generate(graph, Instance("noise_perlin_noise", "perlin_noise", parameters={"scale": 3}))
    facets = generate(graph, Instance("noise_crystal_1", "crystal_1", parameters={"scale": 5}))
    lumps = generate(graph, Instance("noise_clouds_2", "clouds_2", parameters={"scale": 3}))
    grain = generate(
        graph, Instance("noise_fractal_sum_base", "fractal_sum_base_2", parameters={"MinLevel": 5, "MaxLevel": 10})
    ).contrasted((0.35, 0.65))
    speckle = generate(
        graph,
        Instance(
            "noise_fractal_sum_base",
            "fractal_sum_base_2",
            parameters={"MinLevel": 8, "MaxLevel": 10},
        ),
    ).contrasted((0.6, 0.68))
    cracks = (
        generate(graph, Instance("noise_cells_4", "cells_4", parameters={"scale": 3, "disorder": 0.3}))
        .warped(macro, 4.0)
        .through(Instance("edge_detect", "edge_detect", parameters={"edge_width": 0.6, "edge_roundness": 0.5}))
        .inverted()
    )
    chipped = cracks.through(
        Instance(
            "slope_blur",
            "slope_blur_grayscale_2",
            {"Effect": grain.port},
            {"Samples": 8, "Intensity": 0.3},
            outputs=("Slope_Blur",),
            primary_input="Source",
        )
    )

    height = (
        macro.scaled(0.35)
        .added(facets.scaled(0.25))
        .added(lumps.scaled(0.15))
        .blurred(BODY_SMOOTHING)
        .added(grain.scaled(0.012))
        .subtracted(speckle.scaled(0.003))
        .subtracted(cracks.scaled(0.4))
        .subtracted(chipped.scaled(0.15))
        .through(Instance("auto_levels", "auto_levels", outputs=("Output",), primary_input="Input"))
    )
    occlusion = height.through(Instance("rt_ao_v2", "rt_ao", parameters={"height_scale": 0.25, "max_distance": 0.05}))

    tone = facets.scaled(0.35).added(lumps.scaled(0.35)).added(grain.scaled(0.3)).contrasted((0.3, 0.7))
    rock = fill(graph, (0.36, 0.36, 0.37)).mixed(fill(graph, (0.6, 0.59, 0.57)), tone)
    minerals = rock.mixed(fill(graph, (0.74, 0.73, 0.71)), speckle.scaled(0.6))
    base_color = minerals.mixed(fill(graph, (0.18, 0.18, 0.19)), chipped.scaled(0.4).added(cracks.scaled(0.5)))

    roughness = grain.scaled(0.4).added(chipped.scaled(0.6)).remapped((0.7, 0.92))

    base_color.publish(GraphOutput("basecolor", "baseColor", grayscale=False))
    height.publish(GraphOutput("height", "height"))
    roughness.publish(GraphOutput("roughness", "roughness"))
    occlusion.publish(GraphOutput("ambientocclusion", "ambientOcclusion"))
    return graph
