#!/usr/bin/env bash
# Formats the mod's own C# sources with `dotnet format whitespace`, using the rules in .editorconfig.
# Third-party code (Assets/Plugins, Assets/Scripts/Plugins) is left alone.
#
#   tools/format.sh                 format in place
#   tools/format.sh --check         list files that need formatting; change nothing
#   tools/format.sh --staged        check the staged contents of staged files (the pre-commit hook)
#   tools/format.sh --all-defines   also format code in inactive #if branches (DEBUG, UNITY_EDITOR,
#                                   each editor platform). Folder mode only sees branches that are
#                                   active with no symbols defined, so run this after editing them.
set -euo pipefail

root=$(git rev-parse --show-toplevel)
cd "$root"

includes=(Assets/Scripts/ Assets/Editor/ Assets/Tests/ "Assets/Scenes/Test Scenes/Scripts/")
excludes=(Assets/Scripts/Plugins/)
# Each set turns on the #if branches of one editor platform, plus DEBUG and UNITY_EDITOR.
define_sets=("UNITY_EDITOR;DEBUG;UNITY_EDITOR_LINUX" "UNITY_EDITOR;DEBUG;UNITY_EDITOR_OSX" "UNITY_EDITOR;DEBUG;UNITY_EDITOR_WIN")

check=false staged=false all_defines=false
for arg in "$@"; do
	case $arg in
		--check) check=true ;;
		--staged) staged=true check=true ;;
		--all-defines) all_defines=true ;;
		-h | --help) sed -n '2,10s/^# \{0,1\}//p' "$0"; exit 0 ;;
		*) echo "format.sh: unknown option $arg" >&2; exit 64 ;;
	esac
done
if $staged && $all_defines; then
	echo "format.sh: --staged and --all-defines can't be combined" >&2
	exit 64
fi

dotnet=$(command -v dotnet || true)
if [ -z "$dotnet" ] && [ -x "$HOME/.dotnet/dotnet" ]; then dotnet=$HOME/.dotnet/dotnet; fi
if [ -z "$dotnet" ]; then
	echo "format.sh: dotnet not found (install the .NET SDK); skipping the format check" >&2
	exit 0
fi
export DOTNET_NOLOGO=1

tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT

# Prints the files a `dotnet format --verify-no-changes` run flagged, relative to the repo root.
report() {
	sed -nE 's/^(.*\.cs)\([0-9]+,[0-9]+\): .*/\1/p' "$tmp/out" | sed "s|^$1/||" | sort -u | sed 's/^/  /'
}

fail() {
	echo "These files need formatting:" >&2
	report "$1" >&2
	echo "Run tools/format.sh to fix them, or commit with --no-verify to skip the check." >&2
	exit 1
}

if $staged; then
	files=()
	while IFS= read -r -d '' f; do
		case $f in *.cs) files+=("$f") ;; esac
	done < <(git diff --cached --name-only --diff-filter=ACMR -z -- "${includes[@]}" ":(exclude)${excludes[0]}")
	[ ${#files[@]} -eq 0 ] && exit 0

	# Check what is being committed, not the working tree: copy the staged blobs into a scratch tree.
	printf '%s\0' "${files[@]}" | git checkout-index -z --stdin --prefix="$tmp/tree/"
	git show :.editorconfig > "$tmp/tree/.editorconfig"
	"$dotnet" format whitespace "$tmp/tree" --folder --verify-no-changes > "$tmp/out" 2>&1 || fail "$tmp/tree"
	exit 0
fi

mode=()
$check && mode=(--verify-no-changes)

"$dotnet" format whitespace . --folder --include "${includes[@]}" --exclude "${excludes[@]}" "${mode[@]+"${mode[@]}"}" \
	> "$tmp/out" 2>&1 || { $check && fail "$root"; cat "$tmp/out" >&2; exit 1; }

if $all_defines; then
	# A throwaway project, so the formatter sees the sources with each define set.
	sdk_major=$("$dotnet" --version | cut -d. -f1)
	cat > "$tmp/Format.csproj" <<-EOF
		<Project Sdk="Microsoft.NET.Sdk">
		  <PropertyGroup>
		    <TargetFramework>net$sdk_major.0</TargetFramework>
		    <LangVersion>9.0</LangVersion>
		    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
		    <DefineConstants>\$(FormatDefines)</DefineConstants>
		  </PropertyGroup>
		  <ItemGroup>
		    <Compile Include="$root/Assets/Scripts/**/*.cs" Exclude="$root/Assets/Scripts/Plugins/**" />
		    <Compile Include="$root/Assets/Editor/**/*.cs" />
		    <Compile Include="$root/Assets/Tests/**/*.cs" />
		    <Compile Include="$root/Assets/Scenes/Test Scenes/Scripts/**/*.cs" />
		  </ItemGroup>
		</Project>
	EOF
	for defines in "${define_sets[@]}"; do
		FormatDefines=$defines "$dotnet" format whitespace "$tmp/Format.csproj" "${mode[@]+"${mode[@]}"}" \
			> "$tmp/out" 2>&1 || { $check && fail "$root"; cat "$tmp/out" >&2; exit 1; }
	done
fi
