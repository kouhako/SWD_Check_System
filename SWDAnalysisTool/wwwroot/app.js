const apiBase = "";
const jobsTableBody = document.getElementById("jobsTableBody");
const jobStatusSummary = document.getElementById("jobStatusSummary");
const jobStatusSubmissions = document.getElementById("jobStatusSubmissions");
const jobReportSummary = document.getElementById("jobReportSummary");
const jobReportPairs = document.getElementById("jobReportPairs");
const jobReportRaw = document.getElementById("jobReportOutput");
const btnScanAll = document.getElementById("btnScanAll");
const btnRefreshJobs = document.getElementById("btnRefreshJobs");
const btnFetchReport = document.getElementById("btnFetchReport");
const jobStatusForm = document.getElementById("jobStatusForm");
const jobIdInput = document.getElementById("jobIdInput");
const btnRefreshStudents = document.getElementById("btnRefreshStudents");
const studentsList = document.getElementById("studentsList");
const gallery = document.getElementById("gallery");
const selectedStudentLabel = document.getElementById("selectedStudent");
const imagesMeta = document.getElementById("imagesMeta");
const compareForm = document.getElementById("compareForm");
const studentAInput = document.getElementById("studentAInput");
const studentBInput = document.getElementById("studentBInput");
const compareResult = document.getElementById("compareResult");
const btnCompare = document.getElementById("btnCompare");

let selectedJobId = "";
let selectedStudentId = "";
let latestStudents = [];
let latestReport = null;

const formatDate = (value) => {
  if (!value) return "—";
  const date = new Date(value);
  return date.toLocaleString();
};

const renderJobs = (jobs) => {
  if (!jobs || jobs.length === 0) {
    jobsTableBody.innerHTML = `<tr><td colspan="7" class="muted">Chưa có job nào.</td></tr>`;
    return;
  }

  jobsTableBody.innerHTML = jobs.map(job => {
    const isCompleted = job.status === "Completed";
    return `
      <tr>
        <td><code>${job.jobId}</code></td>
        <td>${job.status}</td>
        <td>${job.progress ?? 0}%</td>
        <td>${job.totalSubmissions ?? 0}</td>
        <td>${formatDate(job.startTime)}</td>
        <td>${formatDate(job.endTime)}</td>
        <td>
          <button class="ghost" data-job="${job.jobId}" ${isCompleted ? "" : "disabled"}>
            Báo cáo
          </button>
        </td>
      </tr>`;
  }).join("");

  jobsTableBody.querySelectorAll("button[data-job]").forEach(btn => {
    btn.addEventListener("click", () => {
      jobIdInput.value = btn.dataset.job;
      selectedJobId = btn.dataset.job;
      jobStatusForm.dispatchEvent(new Event("submit"));
    });
  });
};

const loadJobs = async () => {
  try {
    btnRefreshJobs.disabled = true;
    const res = await fetch(`${apiBase}/api/batch/jobs`);
    if (!res.ok) throw new Error("Không thể tải danh sách jobs");
    const data = await res.json();
    renderJobs(data.jobs ?? []);
  } catch (error) {
    jobsTableBody.innerHTML = `<tr><td colspan="7" class="muted">${error.message}</td></tr>`;
  } finally {
    btnRefreshJobs.disabled = false;
  }
};

const scanAll = async () => {
  try {
    btnScanAll.disabled = true;
    btnScanAll.textContent = "Đang khởi chạy...";
    const res = await fetch(`${apiBase}/api/batch/scan-all`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: "{}"
    });
    if (!res.ok) throw new Error("Không thể bắt đầu scan");
    const data = await res.json();
    selectedJobId = data.jobId;
    jobIdInput.value = data.jobId;
    renderJobStatus(null);
    jobStatusSummary.textContent = "Đã khởi tạo job, vui lòng theo dõi tiến độ...";
    jobReportSummary.textContent = "Job đang chạy. Báo cáo sẽ có sau khi hoàn tất.";
    btnFetchReport.disabled = true;
    loadJobs();
  } catch (error) {
    jobStatusSummary.textContent = error.message;
    jobStatusSubmissions.textContent = "";
  } finally {
    btnScanAll.disabled = false;
    btnScanAll.textContent = "Quét toàn bộ bài làm";
  }
};

const loadJobStatus = async (jobId) => {
  try {
    jobStatusSummary.textContent = "Đang tải...";
    const res = await fetch(`${apiBase}/api/batch/status/${jobId}`);
    if (!res.ok) throw new Error("Không tìm thấy job.");
    const data = await res.json();
    renderJobStatus(data);
    selectedJobId = jobId;
    btnFetchReport.disabled = data.status !== "Completed";
    if (data.status !== "Completed") {
      jobReportSummary.textContent = `Job hiện tại: ${data.status}. Báo cáo sẽ khả dụng khi hoàn tất.`;
      jobReportPairs.innerHTML = "";
    }
  } catch (error) {
    jobStatusSummary.textContent = error.message;
    jobStatusSubmissions.textContent = "";
    btnFetchReport.disabled = true;
  }
};

const loadJobReport = async () => {
  if (!selectedJobId) return;
  try {
    btnFetchReport.disabled = true;
    jobReportSummary.textContent = "Đang tải báo cáo...";
    const res = await fetch(`${apiBase}/api/batch/report/${selectedJobId}`);
    if (!res.ok) throw new Error("Không thể tải báo cáo.");
    const data = await res.json();
    latestReport = data;
    renderReport(data);
  } catch (error) {
    jobReportSummary.textContent = error.message;
    jobReportPairs.innerHTML = "";
  } finally {
    btnFetchReport.disabled = false;
  }
};

const renderStudents = (list) => {
  if (!list || list.length === 0) {
    studentsList.innerHTML = `<p class="muted">Chưa có ảnh nào được trích xuất.</p>`;
    return;
  }

  studentsList.innerHTML = list.map(s => `
    <div class="student-item ${selectedStudentId === s.studentId ? "active" : ""}" data-id="${s.studentId}">
      <span>${s.studentId}</span>
      <span class="muted">${s.imageCount} ảnh</span>
    </div>
  `).join("");

  studentsList.querySelectorAll(".student-item").forEach(item => {
    item.addEventListener("click", () => {
      const id = item.dataset.id;
      selectedStudentId = id;
      renderStudents(latestStudents);
      loadStudentImages(id);
      setCompareInput(id);
    });
  });
};

const loadStudents = async () => {
  try {
    btnRefreshStudents.disabled = true;
    imagesMeta.textContent = "Đang tải danh sách...";
    const res = await fetch(`${apiBase}/api/images/students`);
    if (!res.ok) throw new Error("Không thể tải danh sách ảnh.");
    const data = await res.json();
    latestStudents = data.students ?? [];
    renderStudents(latestStudents);
    imagesMeta.innerHTML = `Tổng: <strong>${data.totalImages}</strong> ảnh từ <strong>${data.totalStudents}</strong> sinh viên.<br>Thư mục: <code>${data.imagesRoot}</code>`;
  } catch (error) {
    imagesMeta.textContent = error.message;
  } finally {
    btnRefreshStudents.disabled = false;
  }
};

const loadStudentImages = async (studentId) => {
  try {
    selectedStudentLabel.textContent = `Đang tải ảnh của ${studentId}...`;
    gallery.innerHTML = "";
    const res = await fetch(`${apiBase}/api/images/students/${encodeURIComponent(studentId)}`);
    if (!res.ok) throw new Error("Không thể tải ảnh.");
    const data = await res.json();
    selectedStudentLabel.textContent = `${studentId} · ${data.imageCount} ảnh`;
    if (!data.images || data.images.length === 0) {
      gallery.innerHTML = `<p class="muted">Không có ảnh nào.</p>`;
      return;
    }
    gallery.innerHTML = data.images.map(img => `
      <a href="${img.url}" target="_blank" rel="noreferrer">
        <img src="${img.url}" alt="${img.fileName}">
      </a>
    `).join("");
  } catch (error) {
    selectedStudentLabel.textContent = error.message;
    gallery.innerHTML = "";
  }
};

const renderJobStatus = (data) => {
  if (!data) {
    jobStatusSummary.textContent = "Chưa có dữ liệu.";
    jobStatusSubmissions.textContent = "";
    return;
  }

  jobStatusSummary.innerHTML = `
    <div class="status-grid">
      ${statusCard("Trạng thái", data.status)}
      ${statusCard("Tiến độ", `${data.progress ?? 0}%`)}
      ${statusCard("Tổng bài", data.totalSubmissions ?? 0)}
      ${statusCard("Bước hiện tại", data.currentStep ?? "—")}
      ${statusCard("Bắt đầu", formatDate(data.startTime))}
      ${statusCard("Kết thúc", formatDate(data.endTime))}
    </div>
  `;

  if (data.report?.submissionDetails?.length) {
    jobStatusSubmissions.classList.remove("muted");
    jobStatusSubmissions.innerHTML = data.report.submissionDetails
      .slice(0, 120)
      .map(detail => `<span class="submission-pill" data-id="${detail.submissionId}">${detail.submissionId} · ${detail.imageCount} ảnh</span>`)
      .join("");

    jobStatusSubmissions.querySelectorAll(".submission-pill").forEach(pill => {
      pill.addEventListener("click", () => setCompareInput(pill.dataset.id));
    });
  } else {
    jobStatusSubmissions.textContent = "Chưa có danh sách bài làm (job đang chạy?).";
  }
};

const statusCard = (label, value) => `
  <div class="status-card">
    <p class="label">${label}</p>
    <p class="value">${value ?? "—"}</p>
  </div>
`;

const renderReport = (report) => {
  if (!report) {
    jobReportSummary.textContent = "Chưa có dữ liệu.";
    jobReportPairs.innerHTML = "";
    jobReportRaw.textContent = "";
    return;
  }

  jobReportSummary.innerHTML = `
    <div class="status-grid">
      ${statusCard("Tổng bài", report.totalSubmissions)}
      ${statusCard("Thời gian tạo", formatDate(report.generatedAt))}
      ${statusCard("Số cặp nổi bật", report.topSimilarPairs?.length ?? 0)}
    </div>
  `;

  if (report.topSimilarPairs?.length) {
    jobReportPairs.innerHTML = `
      <table>
        <thead>
          <tr>
            <th>Student A</th>
            <th>Student B</th>
            <th>Similarity</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          ${report.topSimilarPairs.map(pair => `
            <tr>
              <td>${pair.submissionIdA}</td>
              <td>${pair.submissionIdB}</td>
              <td>${pair.similarityPercentage.toFixed(2)}%</td>
              <td><button class="ghost" data-compare-a="${pair.submissionIdA}" data-compare-b="${pair.submissionIdB}">So sánh</button></td>
            </tr>
          `).join("")}
        </tbody>
      </table>
    `;

    jobReportPairs.querySelectorAll("button[data-compare-a]").forEach(btn => {
      btn.addEventListener("click", () => {
        setCompareInput(btn.dataset.compareA);
        setCompareInput(btn.dataset.compareB);
        compareForm.scrollIntoView({ behavior: "smooth" });
      });
    });
  } else {
    jobReportPairs.innerHTML = `<p class="muted">Không có cặp bài làm nào đáng chú ý.</p>`;
  }

  jobReportRaw.textContent = JSON.stringify(report, null, 2);
};

const setCompareInput = (studentId) => {
  if (!studentAInput.value) {
    studentAInput.value = studentId;
  } else if (!studentBInput.value || studentAInput.value === studentId) {
    studentBInput.value = studentId;
  } else {
    studentAInput.value = studentId;
  }
};

const compareStudents = async (studentA, studentB) => {
  try {
    btnCompare.disabled = true;
    compareResult.textContent = "Đang phân tích bằng Gemini...";

    const res = await fetch(`${apiBase}/api/submission/compare-students`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ studentIdA: studentA, studentIdB: studentB })
    });

    if (!res.ok) {
      const errorData = await res.json().catch(() => ({}));
      throw new Error(errorData.error || "Không thể so sánh hai bài làm.");
    }

    const data = await res.json();
    compareResult.innerHTML = `
      <div class="status-grid">
        ${statusCard(data.studentA.id, `${data.studentA.textLength} ký tự · ${data.studentA.imageCount} ảnh`)}
        ${statusCard(data.studentB.id, `${data.studentB.textLength} ký tự · ${data.studentB.imageCount} ảnh`)}
        ${statusCard("Mức độ giống nhau", data.similarity.similarityLevel)}
      </div>
      <pre class="output">${data.similarity.reportText}</pre>
    `;
  } catch (error) {
    compareResult.textContent = error.message;
  } finally {
    btnCompare.disabled = false;
  }
};

btnScanAll.addEventListener("click", scanAll);
btnRefreshJobs.addEventListener("click", loadJobs);
btnFetchReport.addEventListener("click", loadJobReport);
btnRefreshStudents.addEventListener("click", loadStudents);

jobStatusForm.addEventListener("submit", (event) => {
  event.preventDefault();
  const jobId = jobIdInput.value.trim();
  if (!jobId) {
    jobStatusSummary.textContent = "Vui lòng nhập Job ID.";
    return;
  }
  loadJobStatus(jobId);
});

compareForm.addEventListener("submit", (event) => {
  event.preventDefault();
  const studentA = studentAInput.value.trim();
  const studentB = studentBInput.value.trim();

  if (!studentA || !studentB) {
    compareResult.textContent = "Vui lòng nhập đủ 2 studentId.";
    return;
  }

  compareStudents(studentA, studentB);
});

// Khởi động
loadJobs();
loadStudents();

