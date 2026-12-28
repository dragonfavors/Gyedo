using Gyedo.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Gyedo;

/// <summary>
/// 두 UI 어댑터가 함께 사용하는 View 탐색 및 생성 설정입니다.
/// </summary>
public class ViewManagerConfig
{
    /// <summary>ViewModel 이름에서 교체할 접미사입니다.</summary>
    public string ViewModelNameSuffix { get; set; } = "ViewModel";

    /// <summary>View 이름에 사용할 접미사입니다.</summary>
    public string ViewNameSuffix { get; set; } = "View";

    /// <summary>
    /// Gets or sets the ViewFactory to use
    /// </summary>
    public Func<Type, object> ViewFactory { get; set; }

    /// <summary>
    /// Gets or sets the Assembles to search for views in
    /// </summary>
    public List<Assembly> ViewAssemblies { get; set; }
}

/// <summary>ViewModel 이름과 검색 대상 어셈블리에서 View 타입을 찾습니다.</summary>
public abstract class ViewLocator
{
    private static readonly ILogger logger = LogManager.GetLogger(typeof(ViewLocator));

    private Func<Type, object> _viewFactory; // This is assigned by the ctor

    /// <summary>
    /// Gets or sets the delegate used to retrieve an instance of a view
    /// </summary>
    public Func<Type, object> ViewFactory
    {
        get => this._viewFactory;
        set => this._viewFactory = value ?? throw new ArgumentNullException(nameof(this.ViewFactory));
    }

    private List<Assembly> _viewAssemblies; // This is assigned by the ctor

    /// <summary>
    /// Gets or sets the assemblies which are used for IoC container auto-binding and searching for Views.
    /// </summary>
    public List<Assembly> ViewAssemblies
    {
        get => this._viewAssemblies;
        set => this._viewAssemblies = value ?? throw new ArgumentNullException(nameof(this.ViewAssemblies));
    }

    private Dictionary<string, string> _namespaceTransformations = new();

    /// <summary>
    /// Gets or sets a set of transformations to be applied to the ViewModel's namespace: string to find -> string to replace it with
    /// </summary>
    public Dictionary<string, string> NamespaceTransformations
    {
        get => this._namespaceTransformations;
        set => this._namespaceTransformations = value ?? throw new ArgumentNullException(nameof(this.NamespaceTransformations));
    }

    private string _viewNameSuffix = "View";

    /// <summary>
    /// Gets or sets the suffix replacing 'ViewModel' (see <see cref="ViewModelNameSuffix"/>). Defaults to 'View'
    /// </summary>
    public string ViewNameSuffix
    {
        get => this._viewNameSuffix;
        set => this._viewNameSuffix = value ?? throw new ArgumentNullException(nameof(this.ViewNameSuffix));
    }

    private string _viewModelNameSuffix = "ViewModel";

    /// <summary>
    /// Gets or sets the suffix of ViewModel names, defaults to 'ViewModel'. This will be replaced by <see cref="ViewNameSuffix"/>
    /// </summary>
    public string ViewModelNameSuffix
    {
        get => this._viewModelNameSuffix;
        set => this._viewModelNameSuffix = value ?? throw new ArgumentNullException(nameof(this.ViewModelNameSuffix));
    }

    /// <summary>
    /// Initialises a new instance of the <see cref="ViewLocator"/> class, with the given viewFactory
    /// </summary>
    /// <param name="config">Configuration object</param>
    protected ViewLocator(ViewManagerConfig config)
    {
#pragma warning disable CA2208 // Instantiate argument exceptions correctly
        // Config.ViewAssemblies cannot be null - ViewManagerConfig ensures this
        if (config.ViewFactory == null)
            throw new ArgumentNullException("viewFactory");
        if (config.ViewAssemblies == null)
            throw new ArgumentNullException("viewAssemblies");
#pragma warning restore CA2208 // Instantiate argument exceptions correctly

        this.ViewFactory = config.ViewFactory;
        this.ViewAssemblies = config.ViewAssemblies;
        this.ViewModelNameSuffix = config.ViewModelNameSuffix;
        this.ViewNameSuffix = config.ViewNameSuffix;
    }

    /// <summary>
    /// Given the expected name for a view, locate its type (or return null if a suitable type couldn't be found)
    /// </summary>
    /// <param name="viewName">View name to locate the type for</param>
    /// <param name="extraAssemblies">Extra assemblies to search through</param>
    /// <returns>Type for that view name</returns>
    protected virtual Type ViewTypeForViewName(string viewName, IEnumerable<Assembly> extraAssemblies)
    {
        return this.ViewAssemblies.Concat(extraAssemblies).Select(x => x.GetType(viewName)).FirstOrDefault(x => x != null);
    }

    /// <summary>
    /// Given the full name of a ViewModel type, determine the corresponding View type name
    /// </summary>
    /// <remarks>
    /// This is used internally by LocateViewForModel. If you override LocateViewForModel, you
    /// can simply ignore this method.
    /// </remarks>
    /// <param name="modelTypeName">ViewModel type name to get the View type name for</param>
    /// <returns>View type name</returns>
    protected virtual string ViewTypeNameForModelTypeName(string modelTypeName)
    {
        string transformed = modelTypeName;

        foreach (KeyValuePair<string, string> transformation in this.NamespaceTransformations)
        {
            if (transformed.StartsWith(transformation.Key + "."))
            {
                transformed = transformation.Value + transformed.Substring(transformation.Key.Length);
                break;
            }
        }

        transformed = Regex.Replace(transformed,
            string.Format(@"(?<=.){0}(?=s?\.)|{0}$", Regex.Escape(this.ViewModelNameSuffix)),
            Regex.Escape(this.ViewNameSuffix));

        return transformed;
    }

    /// <summary>
    /// Given the type of a model, locate the type of its View (or throw an exception)
    /// </summary>
    /// <param name="modelType">Model to find the view for</param>
    /// <returns>Type of the ViewModel's View</returns>
    protected virtual Type LocateViewForModel(Type modelType)
    {
        string modelName = modelType.FullName;
        string viewName = this.ViewTypeNameForModelTypeName(modelName);
        if (modelName == viewName)
            throw new GyedoViewLocationException(string.Format("Unable to transform ViewModel name {0} into a suitable View name", modelName), viewName);

        // Also include the ViewModel's assembly, to be helpful
        Type viewType = this.ViewTypeForViewName(viewName, new[] { modelType.Assembly });
        if (viewType == null)
        {
            var e = new GyedoViewLocationException(string.Format("Unable to find a View with type {0}", viewName), viewName);
            logger.Error(e);
            throw e;
        }
        else
        {
            logger.Info("Searching for a View with name {0}, and found {1}", viewName, viewType);
        }

        return viewType;
    }
}

/// <summary>
/// Exception raised while attempting to locate a View for a ViewModel
/// </summary>
public class GyedoViewLocationException : Exception
{
    /// <summary>
    /// Name of the View in question
    /// </summary>
    public readonly string ViewTypeName;

    /// <summary>
    /// Initialises a new instance of the <see cref="GyedoViewLocationException"/> class
    /// </summary>
    /// <param name="message">Message associated with the Exception</param>
    /// <param name="viewTypeName">Name of the View this question was thrown for</param>
    public GyedoViewLocationException(string message, string viewTypeName)
        : base(message)
    {
        this.ViewTypeName = viewTypeName;
    }
}

/// <summary>
/// Exception raise when the located View is of the wrong type (Window when expected UserControl, etc)
/// </summary>
public class GyedoInvalidViewTypeException : Exception
{
    /// <summary>
    /// Initialises a new instance of the <see cref="GyedoInvalidViewTypeException"/> class
    /// </summary>
    /// <param name="message">Message associated with the Exception</param>
    public GyedoInvalidViewTypeException(string message)
        : base(message)
    { }
}
