# Atrament release channel

There is no production feed or publisher key in this checkout. An empty configuration makes no request. Updates are independent of the open workspace. The only network component in the application is the optional update reader. It requests a catalog, detached signature and a selected package from a configured HTTPS directory, without cookies, redirects or document data. A local directory also works offline.

## Reader

Open Settings → Updates. Enter a trusted base directory or HTTPS directory URL and the publisher's ECDSA P-256 public key in PEM SubjectPublicKeyInfo format. Obtain the key independently from the publisher. Only trust publishers whose code you intend to run. Choose Stable or Preview. Enable the launch check if desired. The manual check saves these options and shows newer versions on that channel. Each release needs a unique increasing numeric version. Notes are plain text.

Install downloads and verifies a ZIP. A fresh directory under the device preferences folder holds the extracted installation, package and signed catalog. An atomic pointer selects the installation for the next launch of the original application. The launcher checks the catalog, SHA-256 and extracted files again before forwarding. If verification fails, it starts the original executable. A failed pre-activation download leaves the previous pointer intact. Old versions are retained. This is portable installation, without an OS service or registry installer.

No workspace is opened by the installer. The file migrator backs up older schemas before applying transactional migrations. Preserve the versioned backup to open an earlier schema with an earlier application. An earlier executable cannot read a newer schema. The launch check does not install packages automatically.

## Publisher

Build and test a framework-dependent Windows publish directory. Keep the signing private key offline and outside that directory. ZIP the contents of the publish directory at archive root. Required files include Atrament.exe, Atrament.dll, Core.dll, Atrament.deps.json and Atrament.runtimeconfig.json. Include dependencies, native runtimes and dictionaries. No symlinks, absolute paths, parent traversal or duplicate names.

The release directory contains catalog.json, catalog.sig and the named ZIP files. catalog.json is a UTF-8 JSON array of objects with fields Version (three or four decimal components), Channel (Stable or Preview), File (simple ZIP filename), Sha256 (64 hexadecimal characters) and Notes. Use the matching assembly version for each release. catalog.sig is a raw 64-byte IEEE P1363 ECDSA signature over the exact catalog bytes using SHA-256. Do not normalize line endings after signing. Keep the private key out of the release folder and device settings. Publish packages before replacing catalog files.

The reader caps catalogs at 1 MiB, ZIPs at 512 MiB, and expanded contents at 1.5 GiB and 10,000 entries. The local integration test uses temporary keys and inert test files. It never launches a fixture executable. Live production hosting, publisher key custody, channel administration and code signing of Windows executables are outside this build.
