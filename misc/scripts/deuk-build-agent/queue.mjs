// One queue per release. Reserve the first job for each worker so a fast editor build
// cannot claim every template before the other workers finish generating glue.
export async function distribute(hosts, jobs, prepare, build) {
	const workers = [...new Set(hosts)].slice(0, Math.max(1, jobs.length));
	const pending = jobs.slice(workers.length);
	const failed = [];
	const ready = [];
	await Promise.all(workers.map(async (host, i) => {
		try {
			if (!await prepare(host)) return;
			ready.push(host);
			if (i < jobs.length && !await build(host, jobs[i])) failed.push(jobs[i]);
			while (pending.length) {
				const job = pending.shift();
				if (!await build(host, job)) failed.push(job);
			}
		} catch (err) {
			console.error("[release] " + host, err);
			throw err;
		}
	}));
	const unavailable = workers.flatMap((host, i) => !ready.includes(host) && i < jobs.length ? [jobs[i]] : []);
	if (!ready.length) return null;
	for (const job of unavailable) if (!await build(ready[0], job)) failed.push(job);
	return failed.length ? null : ready[0];
}
