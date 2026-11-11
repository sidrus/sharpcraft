from collections.abc import Mapping
from dataclasses import dataclass, field
from itertools import count
from pathlib import Path
from xml.sax.saxutils import quoteattr

type Value = bool | int | float | tuple[int, ...] | tuple[float, ...]

FORMAT_VERSION = "1.1.0.202401"
GRAYSCALE_CHANNELS = 2
COLOR_TEXTURE = 1
GRAYSCALE_TEXTURE = 2
SIXTEEN_BITS_PER_CHANNEL = 1


@dataclass(frozen=True)
class Port:
    node: int
    output: int
    color: bool = False


@dataclass(frozen=True)
class Filter:
    kind: str
    inputs: Mapping[str, Port] = field(default_factory=dict)
    parameters: Mapping[str, Value] = field(default_factory=dict)


@dataclass(frozen=True)
class Instance:
    package: str
    graph: str
    inputs: Mapping[str, Port] = field(default_factory=dict)
    parameters: Mapping[str, Value] = field(default_factory=dict)
    outputs: tuple[str, ...] = ("output",)
    primary_input: str = "input"
    color_output: bool = False


@dataclass(frozen=True)
class GraphOutput:
    identifier: str
    usage: str
    grayscale: bool = True


class Graph:
    def __init__(self, identifier: str) -> None:
        self._identifier = identifier
        self._uids = count(1_000_000)
        self._nodes: list[str] = []
        self._outputs: list[tuple[int, GraphOutput, Port]] = []
        self._dependencies: dict[str, int] = {}

    @property
    def identifier(self) -> str:
        return self._identifier

    def add_filter(self, node: Filter) -> Port:
        uid = next(self._uids)
        output = next(self._uids)
        color = node.kind == "uniform" or any(port.color for port in node.inputs.values())
        self._nodes.append(
            compose_node(
                uid,
                node.inputs,
                f'<compOutputs><compOutput><uid v="{output}"/><comptype v="{compose_type(color)}"/></compOutput>'
                f'</compOutputs><compImplementation><compFilter><filter v="{node.kind}"/>'
                f"{compose_parameters(node.parameters)}</compFilter></compImplementation>",
            )
        )
        return Port(uid, output, color)

    def add_instance(self, node: Instance) -> dict[str, Port]:
        dependency = self._dependencies.setdefault(node.package, next(self._uids))
        uid = next(self._uids)
        outputs = {identifier: next(self._uids) for identifier in node.outputs}
        comp_outputs = "".join(
            f'<compOutput><uid v="{output}"/><comptype v="{compose_type(node.color_output)}"/></compOutput>'
            for output in outputs.values()
        )
        bridgings = "".join(
            f'<outputBridging><uid v="{output}"/><identifier v="{identifier}"/></outputBridging>'
            for identifier, output in outputs.items()
        )
        self._nodes.append(
            compose_node(
                uid,
                node.inputs,
                f"<compOutputs>{comp_outputs}</compOutputs><compImplementation><compInstance>"
                f'<path v="pkg:///{node.graph}?dependency={dependency}"/>{compose_parameters(node.parameters)}'
                f"<outputBridgings>{bridgings}</outputBridgings></compInstance></compImplementation>",
            )
        )
        return {identifier: Port(uid, output, node.color_output) for identifier, output in outputs.items()}

    def add_output(self, output: GraphOutput, source: Port) -> None:
        self._outputs.append((next(self._uids), output, source))

    def write(self, path: Path) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(self.compose_package(), encoding="utf-8")

    def compose_package(self) -> str:
        dependencies = "".join(
            f'<dependency><filename v="sbs://{package}.sbs"/><uid v="{uid}"/><type v="package"/>'
            f'<fileUID v="0"/><versionUID v="0"/></dependency>'
            for package, uid in self._dependencies.items()
        )
        graph_outputs = "".join(compose_graph_output(uid, output) for uid, output, _ in self._outputs)
        bridges = "".join(
            compose_node(
                next(self._uids),
                {"inputNodeOutput": source},
                f'<compImplementation><compOutputBridge><output v="{uid}"/></compOutputBridge></compImplementation>',
            )
            for uid, _, source in self._outputs
        )
        root_outputs = "".join(
            f'<rootOutput><output v="{uid}"/><format v="0"/><usertag v=""/></rootOutput>' for uid, _, _ in self._outputs
        )
        base_parameters = (
            compose_parameters({"$format": SIXTEEN_BITS_PER_CHANNEL})
            .replace("<parameters>", "<baseParameters>")
            .replace("</parameters>", "</baseParameters>")
        )
        return (
            '<?xml version="1.0" encoding="UTF-8"?><package>'
            f'<identifier v={quoteattr(self._identifier)}/><formatVersion v="{FORMAT_VERSION}"/>'
            f'<updaterVersion v="{FORMAT_VERSION}"/><fileUID v="{{00000000-0000-0000-0000-000000000000}}"/>'
            f'<versionUID v="0"/><dependencies>{dependencies}</dependencies><content><graph>'
            f'<identifier v={quoteattr(self._identifier)}/><uid v="{next(self._uids)}"/>'
            f"<graphOutputs>{graph_outputs}</graphOutputs><compNodes>{''.join(self._nodes)}{bridges}</compNodes>"
            f"{base_parameters}<root><rootOutputs>{root_outputs}</rootOutputs></root></graph></content></package>"
        )


def compose_node(uid: int, inputs: Mapping[str, Port], body: str) -> str:
    connections = "".join(
        f'<connection><identifier v="{entry}"/><connRef v="{port.node}"/><connRefOutput v="{port.output}"/>'
        "</connection>"
        for entry, port in inputs.items()
    )
    position = (uid % 1000) * 40
    return (
        f'<compNode><uid v="{uid}"/><connections>{connections}</connections>'
        f'<GUILayout><gpos v="{position} 0 0"/></GUILayout>{body}</compNode>'
    )


def compose_type(color: bool) -> int:
    return COLOR_TEXTURE if color else GRAYSCALE_TEXTURE


def compose_graph_output(uid: int, output: GraphOutput) -> str:
    channels = f'<channels v="{GRAYSCALE_CHANNELS}"/>' if output.grayscale else ""
    return (
        f'<graphoutput><identifier v="{output.identifier}"/><uid v="{uid}"/>'
        f'<usages><usage><components v="RGBA"/><name v="{output.usage}"/></usage></usages>{channels}</graphoutput>'
    )


def compose_parameters(parameters: Mapping[str, Value]) -> str:
    entries = "".join(
        f'<parameter><name v="{name}"/><relativeTo v="0"/><paramValue>{compose_value(value)}</paramValue></parameter>'
        for name, value in parameters.items()
    )
    return f"<parameters>{entries}</parameters>"


def compose_value(value: Value) -> str:
    match value:
        case bool():
            return f'<constantValueBool v="{int(value)}"/>'
        case int():
            return f'<constantValueInt32 v="{value}"/>'
        case float():
            return f'<constantValueFloat v="{value}"/>'
        case tuple() if all(isinstance(item, int) for item in value):
            return f'<constantValueInt{len(value)} v="{" ".join(str(item) for item in value)}"/>'
        case tuple():
            return f'<constantValueFloat{len(value)} v="{" ".join(str(float(item)) for item in value)}"/>'
