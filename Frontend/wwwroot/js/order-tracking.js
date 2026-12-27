const trackingReview = document.getElementById(location.hash.slice(1));
if (trackingReview?.matches("details.tracking-review")) {
    const completedCard = trackingReview.closest(".completed-delivery-card");
    if (completedCard) completedCard.open = true;
    trackingReview.open = true;
    trackingReview.scrollIntoView({ block: "nearest" });
}

