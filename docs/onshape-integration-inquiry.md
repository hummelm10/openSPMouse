# Draft inquiry to Onshape about 3D mouse integration

**Status:** Draft only; not sent.

**To:** onshape-developer-relations@ptc.com

**Subject:** Supported path for an open-source six-axis mouse integration

Hello Onshape Partner Development team,

I am developing OpenSPMouse, a GPL-3.0 Windows 10/11 application for the
discontinued SpacePilot Pro. It reads the device through Windows HID and lets
users map its buttons and LCD. I would like to support user-driven six-axis
navigation in Onshape Part Studios and Assemblies without installing 3DxWare.

The published element-tab messages appear to let an extension request camera
properties, but I have not found a documented way to update the active
viewport camera continuously. Is there a supported API or partner integration
for translation, rotation, and zoom from a local input device? If so, could you
point me to its documentation, access requirements, and distribution terms?

If no public camera interface is available, is there a sanctioned way for an
independently written, open-source local service to interoperate with Onshape's
existing 3D mouse connection? I would appreciate written guidance on the
protocol, permission, branding, licensing, and review requirements before
developing or distributing such an adapter. I do not intend to copy vendor
code or artwork.

The current prototype uses a narrow Chrome/Edge extension only to identify
whether the focused tab is an Onshape document. A user can label a document
element as a Part Studio, Assembly, or Drawing in the extension; that choice
stays in browser storage. The extension sends the canonical site origin,
selected page type, and local browser-window identity to a per-user native
host. It does not send document IDs, URLs, model data, or page contents to
OpenSPMouse. Is there a documented, distributable way to identify an Onshape
element's type automatically without embedding an OAuth client secret in a
browser extension? A future end-user version would use the browser's extension
store and ask the user to install it. Are there Onshape requirements for this
extension, native host, privacy disclosure, or publication outside the
Onshape App Store?

The goal is an integration that users can install and remove cleanly and that
stops sending motion as soon as Onshape loses focus. Please let me know the
appropriate technical and terms review path.

Thank you,

OpenSPMouse project maintainer

## References for review

- [Onshape element-tab extension messages](https://onshape-public.github.io/docs/app-dev/messages/element-tab/)
- [Onshape 3Dconnexion support](https://cad.onshape.com/help/Content/Plans/my_account_preferences.htm)
- [Onshape Terms of Use](https://www.onshape.com/en/legal/terms-of-use)
- [Onshape app integration FAQ and Partner Development contact](https://www.onshape.com/en/app-integrations/faq)
