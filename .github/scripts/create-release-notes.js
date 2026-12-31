// Lists the pull requests of a release by the conventional commit type in their title.
//
// Called from .github/workflows/build.yml through actions/github-script. GitHub finds the pull requests, but can only
// sort them by label, and unlike the title, nothing enforces the labels.

const BREAKING_CHANGES = "⚠️ Breaking changes";
const OTHER_CHANGES = "🧰 Maintenance";
const CATEGORY_OF_TYPE = new Map([
	["feat", "🚀 New features"],
	["fix", "🐞 Bug fixes"],
	["docs", "📖 Documentation"],
]);

function getCategory(entry) {
	const [, type, breaking] = /^\* (\w+)(?:\([^)]*\))?(!)?:/.exec(entry) ?? [];
	return breaking ? BREAKING_CHANGES : CATEGORY_OF_TYPE.get(type) ?? OTHER_CHANGES;
}

module.exports = async function createReleaseNotes({ github, context, tag }) {
	const { data } = await github.rest.repos.generateReleaseNotes({ ...context.repo, tag_name: tag });

	// Only the first section lists pull requests by their title, the next one lists the new contributors.
	const [, changes, rest] = /^## What's Changed\n(.*?)(?=^## |^\*\*Full Changelog|(?![\s\S]))([\s\S]*)$/ms.exec(data.body) ?? [];
	if (changes === undefined) {
		return data.body;
	}

	const entries = changes.split("\n").filter((line) => line.startsWith("* "));
	const sections = [BREAKING_CHANGES, ...CATEGORY_OF_TYPE.values(), OTHER_CHANGES]
		.map((category) => [category, entries.filter((entry) => getCategory(entry) === category)])
		.filter(([, items]) => items.length > 0)
		.map(([category, items]) => `### ${category}\n${items.join("\n")}\n`);
	return `## What's Changed\n${sections.join("\n")}\n${rest}`;
};
