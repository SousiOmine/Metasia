#!/usr/bin/env bash
set -euo pipefail

usage() {
    cat <<'EOF'
使い方: scripts/release-preview.sh [--yes] [--dry-run] [package...]

versions.props に書かれたプレビュー版でタグを作成し、origin へ push します。
push すると GitHub Actions の Release workflow が動き、エディタの GitHub Release と
NuGet パッケージを公開します。

package には editor, core, abstractions, plugin を指定できます。省略すると全部です。
  --dry-run  作成するタグを表示するだけで、タグの作成と push を行いません。
  --yes      確認を求めずに実行します。
EOF
}

REPO_ROOT="$(git rev-parse --show-toplevel)"
cd "$REPO_ROOT"

YES=0
DRY_RUN=0
SELECTED=()
while [[ $# -gt 0 ]]; do
    case "$1" in
        -h|--help)
            usage
            exit 0
            ;;
        --yes|-y)
            YES=1
            ;;
        --dry-run)
            DRY_RUN=1
            ;;
        -*)
            echo "不明なオプションです: $1" >&2
            usage >&2
            exit 1
            ;;
        *)
            SELECTED+=("$1")
            ;;
    esac
    shift
done

if [[ ${#SELECTED[@]} -eq 0 ]]; then
    SELECTED=(editor core abstractions plugin)
fi

version_property() {
    case "$1" in
        editor) echo "MetasiaEditorVersion" ;;
        core) echo "MetasiaCoreVersion" ;;
        abstractions) echo "MetasiaAbstractionsVersion" ;;
        plugin) echo "MetasiaPluginVersion" ;;
        *) return 1 ;;
    esac
}

read_version() {
    sed -n "s:.*<$1>\(.*\)</$1>.*:\1:p" versions.props | head -n 1
}

contains() {
    local needle="$1"
    shift
    local item
    for item in "$@"; do
        if [[ "$item" == "$needle" ]]; then
            return 0
        fi
    done
    return 1
}

VALIDATED=()
for package in "${SELECTED[@]}"; do
    if ! version_property "$package" >/dev/null; then
        echo "不明なパッケージ名です: $package" >&2
        echo "指定できるのは editor, core, abstractions, plugin です。" >&2
        exit 1
    fi
    if [[ ${#VALIDATED[@]} -gt 0 ]] && contains "$package" "${VALIDATED[@]}"; then
        echo "パッケージ名が重複しています: $package" >&2
        exit 1
    fi
    VALIDATED+=("$package")
done
SELECTED=("${VALIDATED[@]}")

BRANCH="$(git branch --show-current)"
if [[ "$BRANCH" != "v1" ]]; then
    echo "v1 ブランチで実行してください。現在のブランチ: ${BRANCH:-detached HEAD}" >&2
    exit 1
fi

if [[ -n "$(git status --porcelain)" ]]; then
    echo "作業ツリーに未コミットの変更があります。コミットしてから実行してください。" >&2
    git status --short >&2
    exit 1
fi

git fetch --quiet origin "refs/heads/v1:refs/remotes/origin/v1"
HEAD_COMMIT="$(git rev-parse HEAD)"
if [[ "$HEAD_COMMIT" != "$(git rev-parse refs/remotes/origin/v1)" ]]; then
    echo "v1 の HEAD が origin/v1 と一致しません。push してから実行してください。" >&2
    exit 1
fi

NEW_TAGS=()
for package in "${SELECTED[@]}"; do
    prop="$(version_property "$package")"
    version="$(read_version "$prop")"
    if [[ -z "$version" ]]; then
        echo "versions.props に <$prop> が見つかりません。" >&2
        exit 1
    fi
    if [[ ! "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+-[0-9A-Za-z][0-9A-Za-z.-]*(\+[0-9A-Za-z][0-9A-Za-z.-]*)?$ ]]; then
        echo "プレビュー版として扱えない版です: $prop=$version" >&2
        echo "0.7.0-preview.1 のようにプレリリース識別子を付けた版にしてください。" >&2
        exit 1
    fi
    tag="${package}-v${version}"

    if git rev-parse -q --verify "refs/tags/$tag" >/dev/null; then
        if [[ "$(git rev-parse "refs/tags/$tag^{commit}")" != "$HEAD_COMMIT" ]]; then
            echo "ローカルのタグ $tag が別のコミットを指しています。" >&2
            exit 1
        fi
    fi

    remote_tag="$(git ls-remote origin "refs/tags/$tag")"
    if [[ -n "$remote_tag" ]]; then
        if [[ "${remote_tag%%$'\t'*}" == "$HEAD_COMMIT" ]]; then
            echo "リモートに作成済みのタグをスキップします: $tag"
            continue
        fi
        echo "リモートに別のコミットを指すタグ $tag があります。" >&2
        exit 1
    fi

    NEW_TAGS+=("$tag")
done

if [[ ${#NEW_TAGS[@]} -eq 0 ]]; then
    echo "新しく push するタグはありません。"
    exit 0
fi

echo "作成して push するタグ:"
for tag in "${NEW_TAGS[@]}"; do
    echo "  $tag"
done
echo "公開先: https://github.com/SousiOmine/Metasia/actions/workflows/release.yml"

if [[ $DRY_RUN -eq 1 ]]; then
    echo "dry-run のため、タグの作成と push は行いません。"
    exit 0
fi

if [[ $YES -ne 1 ]]; then
    read -r -p "この内容でタグを作成して origin へ push しますか? [y/N] " answer
    case "$answer" in
        y|Y|yes|YES) ;;
        *)
            echo "中止しました。"
            exit 1
            ;;
    esac
fi

for tag in "${NEW_TAGS[@]}"; do
    if ! git rev-parse -q --verify "refs/tags/$tag" >/dev/null; then
        git tag "$tag"
    fi
done

git push origin "${NEW_TAGS[@]}"

echo "タグを push しました。GitHub Actions の完了を確認してください。"
echo "https://github.com/SousiOmine/Metasia/actions/workflows/release.yml"
