from dataclasses import dataclass, replace

from block_materials.sbs import Filter, Graph, GraphOutput, Instance, Port

ADD = 1
SUBTRACT = 2
MULTIPLY = 3
MAX = 5


@dataclass(frozen=True)
class Signal:
    graph: Graph
    port: Port

    def scaled(self, amplitude: float) -> "Signal":
        return self.remapped((0.0, amplitude))

    def remapped(self, output_range: tuple[float, float]) -> "Signal":
        low, high = output_range
        return self.apply(Filter("levels", parameters={"leveloutlow": (low,) * 4, "levelouthigh": (high,) * 4}))

    def contrasted(self, input_range: tuple[float, float]) -> "Signal":
        low, high = input_range
        return self.apply(Filter("levels", parameters={"levelinlow": (low,) * 4, "levelinhigh": (high,) * 4}))

    def inverted(self) -> "Signal":
        return self.remapped((1.0, 0.0))

    def added(self, other: "Signal") -> "Signal":
        return self.blended(other, ADD)

    def subtracted(self, other: "Signal") -> "Signal":
        return self.blended(other, SUBTRACT)

    def multiplied(self, other: "Signal") -> "Signal":
        return self.blended(other, MULTIPLY)

    def maximum(self, other: "Signal") -> "Signal":
        return self.blended(other, MAX)

    def blended(self, other: "Signal", mode: int) -> "Signal":
        return self.apply(Filter("blend", {"source": other.port}, {"blendingmode": mode}))

    def mixed(self, other: "Signal", mask: "Signal") -> "Signal":
        return self.apply(Filter("blend", {"source": other.port, "opacity": mask.port}))

    def warped(self, gradient: "Signal", intensity: float) -> "Signal":
        return self.apply(Filter("warp", {"inputgradient": gradient.port}, {"intensity": intensity}))

    def blurred(self, intensity: float) -> "Signal":
        return self.apply(Filter("blur", parameters={"intensity": intensity}))

    def apply(self, node: Filter) -> "Signal":
        primary = "destination" if node.kind == "blend" else "input1"
        return Signal(self.graph, self.graph.add_filter(replace(node, inputs={primary: self.port, **node.inputs})))

    def through(self, node: Instance) -> "Signal":
        return generate(self.graph, replace(node, inputs={node.primary_input: self.port, **node.inputs}))

    def publish(self, output: GraphOutput) -> None:
        self.graph.add_output(output, self.port)


def generate(graph: Graph, node: Instance) -> Signal:
    return Signal(graph, graph.add_instance(node)[node.outputs[0]])


def fill(graph: Graph, color: tuple[float, float, float]) -> Signal:
    return Signal(graph, graph.add_filter(Filter("uniform", parameters={"outputcolor": (*color, 1.0)})))
