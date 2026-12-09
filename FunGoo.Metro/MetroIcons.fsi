namespace FunGoo.Metro

open Goo

/// Material Symbols icons for Metro, built on core <c>SvgSource.Parse</c> and <c>Svg</c>.
///
/// Icon path data is vendored from the goo-widgets repository in this repo
/// (<c>goo-widgets/assets/material-symbols/outlined</c>, the source of the former
/// <c>Goo.Widgets.Icons.MaterialIcons</c> bundle), per decision D21. Only icon
/// names used by FunGoo.Metro and samples/MetroGallery are vendored (42 names),
/// plus the names the Metro tests use (settings, save, download, play_arrow,
/// push_pin, content_cut).
[<Sealed; AbstractClass>]
type MetroIcons =

  /// Creates a tinted Material Symbols icon sized to the requested square.
  /// <paramref name="color"/> tints the path; when it is omitted, the text color
  /// of the current core <c>Theme</c> is used. A blank name, a non-positive or
  /// non-finite size, or a name with no vendored path throws, as the former
  /// widgets implementation did.
  static member Create:
    name: string * size: float * [<Struct>] ?color: Color -> Svg
