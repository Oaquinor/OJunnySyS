using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace OJunnySyS.Web.Tests;

// Se ejercitan los eventos que genera Razor. No se llaman métodos privados de las páginas.
// RenderTree es API de infraestructura. Mantener su uso dentro de esta utilidad de pruebas.
#pragma warning disable BL0006
internal sealed class InteractionRenderer(IServiceProvider services)
    : Renderer(services, services.GetRequiredService<ILoggerFactory>())
{
    public override Dispatcher Dispatcher { get; } = Microsoft.AspNetCore.Components.Dispatcher.CreateDefault();
    protected override Task UpdateDisplayAsync(in RenderBatch batch) => Task.CompletedTask;
    protected override void HandleException(Exception exception) => throw new InvalidOperationException("Error de render.", exception);
    protected override IComponent ResolveComponentForRenderMode(Type componentType, int? parentComponentId,
        IComponentActivator componentActivator, IComponentRenderMode renderMode) => componentActivator.CreateInstance(componentType);

    public async Task<int> Mount<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        var root = AssignRootComponentId(InstantiateComponent(typeof(T)));
        await RenderRootComponentAsync(root, ParameterView.FromDictionary(parameters));
        return root;
    }

    private RenderTreeFrame[] Frames(int root)
    {
        var frames = GetCurrentRenderTreeFrames(root);
        return frames.Array[..frames.Count];
    }

    public string Content(int root) => ReadText(Frames(root));

    private static string ReadText(IEnumerable<RenderTreeFrame> frames) =>
        string.Concat(frames.Select(frame => frame.FrameType switch
        {
            RenderTreeFrameType.Text => frame.TextContent,
            RenderTreeFrameType.Markup => frame.MarkupContent,
            _ => ""
        }));

    public IEnumerable<Element> Elements(int root, string tag)
    {
        var frames = Frames(root);
        for (var i = 0; i < frames.Length; i++)
        {
            var frame = frames[i];
            if (frame.FrameType == RenderTreeFrameType.Element && frame.ElementName == tag)
                yield return new Element(this, frames[i..(i + frame.ElementSubtreeLength)]);
        }
    }

    public Element Button(int root, string label) =>
        Elements(root, "button").Single(element => element.Text == label);

    // Volver a resolver el elemento después de cada interacción. Sus eventos pueden cambiar.
    internal sealed class Element(InteractionRenderer renderer, RenderTreeFrame[] frames)
    {
        private IEnumerable<RenderTreeFrame> Attributes =>
            frames.Skip(1).TakeWhile(n => n.FrameType == RenderTreeFrameType.Attribute);

        public string Text => ReadText(frames).Trim();
        public string? Attribute(string name) =>
            Attributes.Where(n => n.AttributeName == name).Select(n => n.AttributeValue?.ToString()).SingleOrDefault();
        public bool Disabled => Attributes.Any(n => n.AttributeName == "disabled" && n.AttributeValue is not false);

        public Task ClickAsync() => Dispatch("onclick", new MouseEventArgs());
        public Task ChangeAsync(string value) => Dispatch("onchange", new ChangeEventArgs { Value = value });

        private Task Dispatch(string name, EventArgs args)
        {
            Assert.IsFalse(Disabled, $"El elemento {Text} está deshabilitado.");
            var handler = Attributes.Single(n => n.AttributeName == name).AttributeEventHandlerId;
            Assert.AreNotEqual(0UL, handler);
            return renderer.DispatchEventAsync(handler, null, args);
        }
    }
}
#pragma warning restore BL0006
