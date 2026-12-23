def can_build(env, platform):
    # 디버그 빌드의 데스크톱만. 릴리스 템플릿과 웹에는 코드가 들어가지 않는다.
    return env.debug_features and platform in ["windows", "linuxbsd", "macos"]


def configure(env):
    pass


def get_doc_classes():
    return ["Gdx"]


def get_doc_path():
    return "doc_classes"
