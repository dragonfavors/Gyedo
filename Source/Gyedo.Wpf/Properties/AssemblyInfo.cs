using System.Runtime.CompilerServices;
﻿using System.Runtime.InteropServices;
using System.Windows.Markup;

// Setting ComVisible to false makes the types in this assembly not visible 
// to COM components.  If you need to access a type in this assembly from 
// COM, set the ComVisible attribute to true on that type.
[assembly: ComVisible(false)]

// The following GUID is for the ID of the typelib if this project is exposed to COM
[assembly: Guid("a557a739-6b61-44d2-a431-889bc11aac9e")]

[assembly: XmlnsDefinition("https://github.com/dragonfavors/Gyedo", "Gyedo.Xaml")]
[assembly: XmlnsPrefix("https://github.com/dragonfavors/Gyedo", "g")]


[assembly: TypeForwardedTo(typeof(Gyedo.ViewManagerConfig))]
[assembly: TypeForwardedTo(typeof(Gyedo.GyedoViewLocationException))]
[assembly: TypeForwardedTo(typeof(Gyedo.GyedoInvalidViewTypeException))]
